using System.Runtime.InteropServices;
using System.Text;

namespace Translate4Me.App;

// This code is used only by the isolated --devices worker. The bundled ggml
// Vulkan backend defines the indices, including its own filtering of devices.
// Do not equate raw Vulkan/DXGI/Task Manager enumeration with these indices.
internal static class WhisperVulkanDevices
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    private static extern IntPtr LoadLibraryExW(string fileName, IntPtr reserved, uint flags);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int DeviceCount();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void DeviceDescription(int index, IntPtr description, nuint size);

    public static WhisperGpuDevice[] Enumerate()
    {
        var architecture = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => "win-x64",
            Architecture.Arm64 => "win-arm64",
            Architecture.X86 => "win-x86",
            _ => throw new PlatformNotSupportedException("GPU detection is unavailable on this architecture.")
        };
        var root = AppContext.BaseDirectory;
        // Whisper.net packages may suffix the DLL with the engine name. Load
        // from app-native files only, not PATH or the current working directory.
        var candidates = Directory.EnumerateFiles(root, "ggml-vulkan*.dll", SearchOption.AllDirectories)
            .Where(path => Path.GetDirectoryName(path)!.Contains(architecture, StringComparison.OrdinalIgnoreCase) ||
                StringComparer.OrdinalIgnoreCase.Equals(Path.GetDirectoryName(path), Path.TrimEndingDirectorySeparator(root)))
            .OrderByDescending(path => Path.GetDirectoryName(path)!.Contains(architecture, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (candidates.Length == 0)
            throw new InvalidOperationException("Bundled Vulkan backend not found. Manual Vulkan device indices remain available.");
        foreach (var candidate in candidates)
        {
            // LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_DEFAULT_DIRS:
            // use matching sibling native dependencies rather than another backend.
            var library = LoadLibraryExW(candidate, IntPtr.Zero, 0x00000100 | 0x00001000);
            if (library == IntPtr.Zero) continue;
            if (!NativeLibrary.TryGetExport(library, "ggml_backend_vk_get_device_count", out var countAddress) ||
                !NativeLibrary.TryGetExport(library, "ggml_backend_vk_get_device_description", out var nameAddress))
            {
                NativeLibrary.Free(library);
                continue;
            }
            var count = Marshal.GetDelegateForFunctionPointer<DeviceCount>(countAddress)();
            if (count is < 0 or > 16) throw new InvalidDataException("Vulkan backend reported an invalid device count.");
            var describe = Marshal.GetDelegateForFunctionPointer<DeviceDescription>(nameAddress);
            var devices = new List<WhisperGpuDevice>();
            var memory = Marshal.AllocHGlobal(1024);
            try
            {
                var bytes = new byte[1024];
                for (int i = 0; i < count; i++)
                {
                    Array.Clear(bytes);
                    Marshal.Copy(bytes, 0, memory, bytes.Length);
                    describe(i, memory, (nuint)bytes.Length);
                    Marshal.Copy(memory, bytes, 0, bytes.Length);
                    int end = Array.IndexOf(bytes, (byte)0);
                    var name = Encoding.UTF8.GetString(bytes, 0, end < 0 ? bytes.Length : end).Trim();
                    devices.Add(new(i, string.IsNullOrWhiteSpace(name) ? $"Vulkan device {i}" : name));
                }
            }
            finally { Marshal.FreeHGlobal(memory); }
            // Keep this library resident until this short-lived probe exits.
            return devices.ToArray();
        }
        throw new InvalidOperationException("Vulkan backend device discovery unavailable (driver, dependencies or native exports). Use manual indices.");
    }
}
