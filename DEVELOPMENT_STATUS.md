# Development status

## Phase 1 — Initial lesson and translation workspace

Feature branch: `feature/phase-1-learning-workspace`

Implemented scope:
- Separate portable core, .NET 10 WinForms desktop application and console smoke-test project.
- UTF-8 French and Mandarin course definitions; each contains six lessons of eight phrases.
- Course/lesson switching, study navigation, native speech including slower playback, Google reference page, writing recall/check, mark learned and resume progress.
- Translator with explicit browser handoff, language selection and manual Google speaker interaction.

### Phase 1 startup hotfix

- Fixed early combo box selection before data-bound items are realized. Course and language choices are now populated synchronously; defaults use language codes.
- Added a Windows form smoke test for construction, visible controls, language defaults, course switching and resume persistence using a temporary progress directory.
- Startup errors now return a nonzero exit code and write diagnostic details to `%LOCALAPPDATA%\Translate4Me\startup-error.log`.

### Windows manual acceptance

- [ ] Build succeeds; application starts without needing an API key.
- [ ] Select French; open Greetings; Bonjour displays with English meaning and note.
- [ ] Listen plays French with its matching installed voice. Slow changes rate; Stop interrupts. If no voice is available, the missing-voice error is clear.
- [ ] Google playback fills Bonjour on Google Translate in the Translate tab; its speaker icon plays the French phrase. External browser fallback opens the same text.
- [ ] Return to Learn and see the same phrase.
- [ ] Enable Writing practice; target text/note and playback are hidden until reveal. Incorrect response does not mark the phrase learned. Correct response does; reveal and study mode work.
- [ ] Mark a phrase learned and navigate; lesson and overall counts update, next/previous work, and learned state survives restarting.
- [ ] Switch to Mandarin; characters and tone-marked pinyin display correctly. Google source language is Simplified Chinese; Windows uses a matching Chinese voice or a clear missing-voice message.
- [ ] Close/reopen; selected course, last lesson, last phrase, and progress restore independently.
- [ ] Translate arbitrary text using source/target selectors and swap. Google's own full language list remains accessible.
- [ ] Unavailable internet or missing WebView2 runtime yields a useful notice/fallback without losing the current lesson.
- [ ] Resize the application; controls and Chinese characters remain readable.

### Limits
No microphone recording, pronunciation grading, automated Google speaker clicks, native machine-translation result parsing, complete fluency course, or automatic spaced repetition in this phase.
