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

## Phase 2A — Listening, practice and review

Same feature branch; Phase 1 startup hotfix retained. User verified French playback and completed Greetings and Introductions before this update.

- New **Practice** tab: selected-lesson or due-review sessions, listening (hidden target text), reading-to-English, and English-to-target multiple choice. The correct phrase and note appear only after answering or explicitly revealing. Skipped questions are not graded.
- Every graded practice answer is tracked independently from the Learn tab's existing learned flags. Previously learned phrases are immediately due. The simple review schedule advances on correct due answers (1, 3, 7, 14, 30, 60 days), resets to 10 minutes after mistakes/reveal, and does not extend an interval for repeated early correct answers.
- **Voice settings** tab: inspect compatible installed desktop voices; automatic, named, male, female, or random choice; independent per-language normal/slow speeds; sample playback; refresh after installation. Random avoids immediate repetitions when possible. Chinese requires a matching culture to avoid inadvertently selecting Cantonese.
- No new course content or language pack requirements. Existing Phase 1 progress remains valid. Review and voice preferences are additional keys in the same local progress file.

### Phase 2A manual acceptance

- [ ] Update and start the app; learned counts and last lesson/phrase from Phase 1 remain intact.
- [ ] In Practice, choose Selected lesson and Listening; target phrase, English answer and note are hidden before answering. Listen/Slow play the current question. Correct and incorrect choices reveal the target and explanation; Next advances.
- [ ] Try reading and English-to-phrase exercises, and check Show answer and Skip.
- [ ] Choose Due review; learned phrases from prior sessions appear. Correct due answers are scheduled for a later date; an incorrect/revealed answer becomes due again after 10 minutes. Early correct practice does not postpone the existing due date.
- [ ] Leaving Practice for Learn preserves the current lesson/phrase; changing the lesson or scope starts a fresh practice session without deleting recorded results.
- [ ] In Voice settings choose French; inspect available voices; test normal/slow speeds, select a specific installed voice or gender, and try random if multiple voices are available.
- [ ] Adjust French preference/rates, switch to Mandarin, confirm independent defaults, change Mandarin settings, restart, and verify both sets persist.
- [ ] Missing or unavailable requested voice yields a clear message; a newly installed voice can be refreshed without restarting.
- [ ] Phase 1 Google translation and Windows audio still work. Verify the new tabs are readable at your usual display scaling.

### Remaining

Full grammar lessons, lesson-level assessments, spaced vocabulary cards, typing in both translation directions, natural/OneCore voices if not exposed to the desktop speech API, microphone and phoneme/tone assessment, and personalized courses are future work.
