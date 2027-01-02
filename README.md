# Translate4Me

A Windows desktop language-learning and translation studio. Start with a structured beginner course, listen to phrases at normal or slow speed, practice recalling the written phrase, and return to your progress later.

## Phase 1

- French (France) and Mandarin Chinese (Simplified Chinese), six introductory lessons each, eight study phrases per lesson.
- Individual vocabulary, phrases, grammar/context notes, and pronunciation pointers (Mandarin includes tone-marked pinyin).
- Learn mode displays the target phrase, English gloss, and note. Writing practice hides the target phrase and checks a typed response. Exact-answer checking does not claim to recognize all valid translations.
- Direct Windows speech at normal and slower speed, using an enabled desktop voice of the requested language. The app reports missing voices rather than silently reading with the wrong language.
- Google Translate as an embedded, user-controlled WebView2 page. A lesson's Google playback button pre-fills the target phrase for listening. Click Google's speaker icon; Google playback is not automated. An external-browser fallback is available.
- Translation workspace with source/target selectors, swap, multilingual text input and the embedded Google site. The site itself offers its full set of translation languages.
- Local progress per course, with resume position and learned-phrase tracking. Revisit a learned phrase and select **Mark incomplete** to undo its completion without advancing or deleting previous review or assessment results.

These are introductory lessons, not complete CEFR-level courses or assessments of fluency.

## Phase 2A — Practice and voices

- **Practice:** select a lesson or due review, then choose listening, reading (target → English), or English → target multiple choice. Listening hides the text until answering or revealing. Skip does not record a grade. Review results do not change the Learn tab's existing learned markers.
- **Spaced review:** former learned phrases are due immediately. Correct due questions advance through 1, 3, 7, 14, 30 and 60 days; a missed or revealed answer is due in 10 minutes. Correct early practice does not postpone the due date. A session is a snapshot; starting a new due-review session recalculates the due queue.
- **Voice settings:** automatic, specific installed voice, male, female, and random selection with independent normal/slow speeds per language; test playback, see compatible voices and refresh after installing new ones. Random avoids consecutive identical voices if possible. Some natural Narrator voices are not exposed by the desktop speech API. A missing requested voice is reported rather than substituted silently.
- Existing Phase 1 progress is compatible. Voice settings and review records are stored alongside existing progress.


## Phase 2B — Grammar, vocabulary, writing and assessments

- **Lesson guide:** grammar explanations and examples, six key vocabulary words per lesson, pronunciation playback, and shortcuts to vocabulary flashcards and assessments.
- **Written practice:** type a translation in either direction. Curated alternative answers are accepted; this is not a general semantic translation evaluator. Casing and punctuation are ignored, accents and Chinese characters matter. French accent buttons and Chinese IME input are supported.
- **Flashcards:** choose a prompt in either language, reveal, then self-rate Knew it or Again. Revealing alone is not a grade. Lesson vocabulary has a separate scheduled review deck.
- **Lesson assessment:** one mixed question per phrase, choices and written answers, no reveal, skipped answers count against the final score. 80% passes; latest and best score persist separately from reviews and learned markers. An unfinished assessment is not recorded.
- Progress and preferences from prior phases are retained.

## Requirements

- Windows 11, Visual Studio 2026 with the .NET desktop development workload, or the .NET 10 SDK.
- Microsoft Edge WebView2 Evergreen Runtime to use the embedded Google page (otherwise use the browser fallback).
- An internet connection for Google Translate; content and learning progress are local.
- For direct Windows speech, install the appropriate desktop speech/language voice in Windows Settings. Some Windows natural/OneCore voices may not be exposed to System.Speech; Google playback is available as an alternative.

No Google API key or cloud billing account is required for this first version.

## Run

Open `Translate4Me.slnx` in Visual Studio and set `Translate4Me.App` as the startup project, or run:

```powershell
dotnet run --project src/Translate4Me.App
```

Build and run the dependency-free core smoke-test harness:

```powershell
dotnet build Translate4Me.slnx -c Release
dotnet run --project tests/Translate4Me.SmokeTests -c Release --no-build
dotnet run --project tests/Translate4Me.WindowsSmokeTests -c Release --no-build
```

## Design

- **Translate4Me.Core** contains course records, course validation, progress storage, written answer matching and Google URL construction. It has no Windows dependency.
- **Translate4Me.App** contains the WinForms interface, WebView2 navigation and Windows speech service.
- **Courses** contains UTF-8 JSON course definitions, copied alongside the executable. Additional course files are discovered at startup. Stable course, lesson and phrase IDs preserve progress between revisions. A new course must use valid speech culture and Google language codes, and English meanings for the Phase 1 learning workflow.
- **Translate4Me.SmokeTests** tests course content, Unicode/answer matching, translation URL encoding, legacy progress migration, spaced review, written answer alternatives, vocabulary scheduling, assessment results, question generation, voice selection, and progress round trips.
- **Translate4Me.WindowsSmokeTests** constructs and shows the actual Windows form, checks initialized language and course controls, switches courses, exercises listening/reading review, verifies voice settings and resume with isolated temporary progress. It does not require Google Translate, a microphone or installed speech voices.

If startup fails, the error dialog includes the location of `startup-error.log` with the exception and stack trace.

Progress is stored in `%LOCALAPPDATA%\Translate4Me\progress.json`; WebView2 uses a separate data directory there. No account is required. Microphone access is explicit and only used during recording. Only text sent via the explicit Google actions is passed to the Google site. Its privacy terms apply; do not enter sensitive text. Google Translate page behavior is outside this app's control. The app does not scrape the page, execute Google-page scripts, call undocumented translation or audio endpoints, or bypass rate limits.

## Planned phases

1. **Phase 1**: validate the starter course, listening, translation and progress in actual Windows/Google sessions.
2. **Phase 2**: Phase 2A adds listening/translation multiple choice, spaced review and voice settings. Phase 2B adds grammar, written translation, vocabulary flashcards and lesson assessments. Next: richer course sequencing, more grammar drills, bookmarks and lesson editor/import.
3. **Phase 3**: pronunciation practice, microphone opt-in, playback/record comparison, explicit selection of accent/dialect and reliable speech recognition. Evaluate a provider that offers phoneme-level pronunciation assessment, timing and feedback; do not substitute mere transcription similarity for pronunciation accuracy. Assess Mandarin tones and French phonemes with language-specific support. Prefer an optional local or properly authenticated cloud provider with a clear privacy/cost model.
4. **Phase 4**: translation integration through a supported API if native translation output and direct high-quality Google speech become necessary. Google Translate's public website has no stable application API for invoking its page controls; Google Cloud Translation and Text-to-Speech are separate supported services with authentication and usage costs.

See [DEVELOPMENT_STATUS.md](DEVELOPMENT_STATUS.md) for acceptance checks and scope.

## Phase 3A — Pronunciation practice

Open **Pronunciation** after selecting a phrase in Learn. Listen/Slow use your existing Windows voice preference. Choose a microphone, select Record (Ctrl+R), speak, then press the same button or Ctrl+R to stop (automatic 20-second maximum). Play recording compares your voice by ear with the reference; Check what I said runs offline Windows dictation when an exact-culture desktop recognizer is installed. Discard deletes the in-memory clip; changing phrase, leaving Pronunciation or closing the app also drops it and stops/cancels active operations. Audio is not written to the progress file, saved as recordings or uploaded by this feature. Recording does not need a recognizer or API key.

Speech recognition is distinct from text-to-speech. If the language's recognizer is missing, on Windows 11 use Settings → Time & language → Language & region → the language's options and install Speech recognition if offered. The app uses desktop SAPI recognizers; even an installed Windows language capability may not expose a compatible desktop dictation engine. **Refresh devices** rechecks both microphone and recognizer availability. For example, from an elevated PowerShell window:

```powershell
Get-WindowsCapability -Online | Where-Object Name -like "*fr-FR*" | Format-Table Name, State
Add-WindowsCapability -Online -Name "Language.Speech~~~fr-FR~0.0.1.0"
# For Simplified Chinese (if wanted):
Add-WindowsCapability -Online -Name "Language.Speech~~~zh-CN~0.0.1.0"
```

Close and reopen the app if Windows requires it. In Privacy & security → Microphone ensure microphone access and desktop app access are enabled; choose a real input device or the Windows default. Playback uses the default output device. Test with headphones, listen before recording, and reduce background noise.

Feedback displays the recognizer's transcript, aligned word differences for French and character differences for Mandarin, including accepted course variants. It does not constrain dictation to the expected answer. It is not a phoneme, accent, fluency, or tone assessment, and correct speech can be misrecognized (including homophones). No learned flags, reviews or assessment scores are changed by recording or checking. In particular, Mandarin tone accuracy still requires dedicated acoustic analysis in a later phase.

## Phase 3B — Whisper (local recognition)

In Pronunciation, choose **Whisper** (or **Compare both** when a Windows desktop recognizer is also available). Select the multilingual **Medium** model (1.53 GB), then **Download / repair**. The download is explicit, cancellable, and size/SHA-256 validated before use. Base (148 MB), Small (488 MB) and Large v3 (3.10 GB) are alternatives. Model files live in `%LOCALAPPDATA%\Translate4Me\WhisperModels`, accessible with Model folder. No API key, no Python, and no audio upload; only model downloads need network access.

Record a phrase once and click Check what I said. Compare both independently recognizes the same WAV with both engines and displays separate results. Whisper uses the course language without feeding it the expected phrase. Model loading can take time. GPU mode uses Vulkan with CPU fallback/retry; no CUDA Toolkit is needed for Vulkan, but the GPU driver must support it. Uncheck GPU to force CPU, or change Device (Vulkan device index, not necessarily Task Manager numbering). The native Whisper worker is isolated from the main app to contain errors, and the check may be cancelled. Windows 11 x64, a compatible CPU/driver and the Microsoft Visual C++ 2022 x64 Redistributable may be required by Whisper.net.

Whisper can still confuse or hallucinate short phrases, especially silence and noise. A matching result is evidence of intelligibility, not phoneme-level or tone-level correctness. No learned flags or spaced-review/assessment records are changed by these checks.

Sources: [Whisper.net](https://github.com/sandrohanea/whisper.net), [whisper.cpp multilingual model list](https://github.com/ggml-org/whisper.cpp/tree/master/models).

## Phase 3C — Faster repeated pronunciation checks

Whisper keeps one isolated model worker loaded while you practice. After recording and checking a phrase, repeat **Check what I said** with the same clip or record another phrase. The first check includes model integrity verification, model load and processor setup; warm checks reuse the factory and same-language processor. The result shows those timings and the inference time separately from the end-to-end heading. A change of course language only rebuilds the processor. No expected answer or previous transcript is provided to Whisper.

Use **Detect GPUs** to populate the GPU dropdown from the bundled ggml Vulkan backend. Select a named device or, if detection is unavailable, a manual Vulkan index. Device names identify the requested index, not guaranteed execution; check the runtime and Task Manager. The probe is isolated and does not need a model. **Release model** frees the worker without discarding the current clip. By default, leaving Pronunciation releases the model; **Keep loaded outside tab** retains it between visits. Model/device changes, repair/download, Windows-only recognition, cancellation of a Whisper request and application exit stop the worker as appropriate. A successful CPU retry is retained for the current selection until release/change, to avoid repeating a failing GPU attempt on every phrase.

Models and settings from Phase 3B remain compatible, and recognition is still local text feedback rather than a pronunciation grade.

## Phase 4 — Sound lab: acoustic coaching and ear training

Use **Sound lab → Sound coaching** for the current Learn phrase or an individual sound drill. Select the microphone, **Reference** to hear a local Windows synthesized clip, **Record**, then **Compare sounds**. The exact same cached reference audio is analysed. The plot compares relative pitch in semitones and normalized energy over each clip's own active duration; gaps indicate missing pitch estimates, and the numbers describe the signal rather than phoneme accuracy. If no compatible Windows voice is installed, the learner's recording can still be measured. **Check words** uses the saved Pronunciation engine/model with the same recording, but shows transcript feedback separately.

French and Mandarin drill sets include specific articulation prompts and isolated Mandarin tone targets. Oral-vowel drills may show exploratory F1/F2 resonance estimates when stable; these should not be treated as mouth-position detection or an automated pronunciation score. Tone observations only describe an isolated contour; connected speech and third-tone sandhi need context. Absolute pitch and resonance differ among speakers.

Use **Sound lab → Ear training** to hear a hidden sound, identify it from nearby alternatives and review the correct sound. Due & new review is scheduled separately from course phrases and vocabulary. Replays/skips do not score; only submitted listening answers count. **Practise heard sound** opens the same item in Sound coaching. Recorded audio, acoustic results and references stay in memory, and changing target, leaving the workspace or cancelling invalidates stale results. Existing course progress remains unchanged. When moving directly between Pronunciation and Sound lab, the idle Whisper worker stays loaded; leaving both releases it by default.

References: [YIN pitch estimator](https://doi.org/10.1121/1.1458024), [French close vowel contrasts](https://www.laits.utexas.edu/fi/html/pho/06.html), [Mandarin tones](https://openbooks.lib.msu.edu/chs101/).

### Personal vowel map

In an oral-vowel drill (French lit/lu/loup, si/su/sous, or Mandarin lù/lǜ), record and compare several **separate** takes of each target. The My vowel map chart plots your estimated F1/F2 medians (up to three recent independent reliable recordings per prompt). Rechecking the same clip will not inflate the count. The report includes a cautious personal contrast suggestion after at least two reliable takes each of the front- and back-rounded vowels; if estimates overlap or vary greatly, practise the contrast again instead of assuming a detected error. Only your own recordings are compared in this map; estimates are exploratory. Reset the map or change drill/leave Sound Lab to discard the in-memory measurements.

## Phase 5A — More beginner lessons

Both courses now include ten lessons each. Four new practical units—Travel and transport, Shopping and clothes, Daily routines and plans, and Clarification and learning—add 64 phrases, 48 vocabulary items and 16 grammar explanations across both languages. Existing phrases, progress IDs and settings are unchanged.


## Phase 5B — Recording toggle and guided conversations

In **Pronunciation**, **Sound lab → Sound coaching**, and **Conversation**, press **Record (Ctrl+R)** to start capture, then press the same button (now red and labelled **Stop**) or Ctrl+R again to finish. Holding the shortcut does not toggle repeatedly. The clip remains available for playback and analysis; a 20-second maximum still applies. Playback, recognition, downloads and other long-running operations retain their own cancellation controls. Ctrl+R never starts a microphone in another workspace or in Ear training.

**Conversation** provides three scripted four-turn role-plays in each beginner course: Meet someone, At a café, Find the station. Select a scenario and Start / restart. Listen to the partner (normal or slow Windows voice), optionally show the English meaning, then follow the reply goal. Type a response, or record and transcribe it with the recognition configuration saved in Pronunciation. Compare mode exposes each engine's transcript separately; select **Use transcript**, edit if necessary, and **Check reply**. No transcription is graded automatically. If a reply does not match, retry or Show example, listen to it, then advance. A natural but unlisted reply may be valid; this is a guided exact-variant exercise, not an AI chatbot or accent assessment.

Finish the scene to save its first-try confirmed reply count, latest/best result and completion count. Retries and revealed answers do not earn a first-try point. History is per course and scenario, independent of learned markers, scheduled reviews and assessments. Leaving the tab abandons the unfinished dialogue and discards audio and transcripts. The same local Whisper worker can remain warm when moving directly among the three speech workspaces; it is released outside them unless the existing Keep loaded option is enabled. No new models or services are required for conversation practice.
