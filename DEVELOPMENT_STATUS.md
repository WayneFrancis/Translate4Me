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

## Phase 2B — Grammar, vocabulary and active recall

User confirmed Phase 2A working before this update. Existing phrase IDs, content, learned flags, review records and voice preferences are retained.

- **Lesson guide**: 24 new grammar explanations with examples and 72 key vocabulary entries across all 12 existing lessons. Mandarin examples and vocabulary include pinyin; French notes cover register, gender, agreement, questions and common constructions. Select vocabulary for pronunciation playback.
- **Practice**: written translation in both directions, expected English alternatives, French accented-character insertion, and self-rated flashcards. The checker is deterministic: it ignores case/punctuation and normalizes Unicode, but accents and Chinese characters matter. It accepts authored alternatives, not arbitrary valid paraphrases. Mandarin target writing needs a Chinese input method.
- **Vocabulary decks**: study the selected lesson's vocabulary or review due vocabulary; separate from the existing phrase queue. Flip a flashcard to see its meaning and note, then rate Knew it or Again. Turning it over alone doesn't record a grade. Vocabulary uses the same scheduling intervals without affecting phrase review or learned counts.
- **Lesson assessment**: mixed reading, target choices, and written translation in both directions; one question per phrase, no reveal before submitting, skipped questions count against the score. A completed assessment records last/best results and attempts (80% pass mark). It neither changes learned flags nor schedules reviews; passed lessons are marked in the lesson list and guide. Assessment results are local and are not a formal proficiency certification.
- **Compatibility**: legacy Phase 1/2A progress files load with empty vocabulary and assessment histories. The stored data has additive fields.

### Phase 2B manual acceptance

- [ ] Update and launch. Confirm your previous lesson/phrase, learned flags, phrase reviews and voice preferences remain.
- [ ] In Learn select French Greetings, then Lesson guide. Read the grammar explanations and examples; choose vocabulary and test Listen/Slow.
- [ ] Start vocabulary flashcards from the guide. Check the front doesn't show the answer, Show answer turns it over, and Knew it/Again work only after reveal. Skip doesn't record a grade.
- [ ] Try Practice → Lesson vocabulary with both written translation directions and other exercises. Due vocabulary tracks only reviewed vocabulary; phrase review counts remain independent.
- [ ] In Practice select a phrase lesson; Write English translation: a listed alternate answer is accepted. Write target translation: accents matter, punctuation and casing are normalized. Test French accented-character buttons and Ctrl+Enter.
- [ ] In Mandarin, verify grammar pinyin, vocabulary display and speech playback; use a Chinese keyboard/IME for characters.
- [ ] Start lesson assessment from the guide. Mixed modes appear; reveal is unavailable; an incorrect or skipped answer reduces the final score. Complete all questions and select Finish assessment. A score of 7/8 passes, 6/8 does not. Retake and verify last/best attempt history.
- [ ] Restart and confirm vocabulary schedules, assessment results and existing phrase progress persist. Review a previously passed lesson and confirm a checkmark in the lesson list.
- [ ] Recheck Google playback, existing listening/reading modes, and random/selected voice playback.
- [ ] Inspect guide and typed-answer layouts at your usual display scaling.

### Remaining

Expanded curriculum, listening/written proficiency beyond curated answers, more rigorous grammar drills, natural voices where supported, and microphone-based pronunciation coaching remain future work.

### Phase 2B follow-up — Undo learned status

- In Learn, a completed phrase offers **Mark incomplete** instead of **Mark learned & next**. Undo stays on the current phrase, updates the lesson and course counts and progress bar immediately, and persists the new learned state. A phrase can be marked learned again normally.
- Completion is independent from practice review records, vocabulary progress and assessments. Undo preserves those histories and their due dates; a previously learned phrase that has never been reviewed is no longer automatically due until studied again.
- Added core and Windows smoke coverage for unmarking, re-marking, counts, persistence and independent review history.

Manual acceptance: mark a phrase learned, navigate back, select Mark incomplete, check that the counts decrease without advancing, and restart to confirm the change persists. Mark the phrase learned again if desired.

## Phase 3A — Microphone practice and local transcript feedback

User confirmed the completion undo update. Added an append-only Pronunciation tab tied to the current Learn phrase, with normal/slow reference, phrase navigation, microphone enumeration/selection, up to 20 seconds of recording, playback, discard and optional local dictation. Capture is 16 kHz mono PCM WAV in memory via NAudio; the existing desktop System.Speech engine transcribes from the recording with an exact culture and unconstrained dictation grammar when supported. No cloud credentials, recording uploads, saved audio or learning-progress schema changes. Tab exit and phrase navigation discard the clip and invalidate asynchronous results. Text alignment supports accepted variants, French word tokens and Mandarin characters; it does not evaluate acoustic pronunciation or tone. Missing speech recognizers do not disable audio practice.

### Phase 3A manual acceptance (Windows with a physical microphone)

- [ ] Start on an existing course and check that the current phrase and progress are unchanged. The Pronunciation tab displays the selected phrase, meaning and note.
- [ ] Reference Listen/Slow and Stop reference play with the configured voice. Select the Windows default or a named microphone; Refresh devices re-enumerates inputs and recognizers.
- [ ] Click Record; the microphone starts only on that explicit action. Speak, then Stop recording. Check the reported duration, Play recording, stop playback, and compare against the reference. The capture stops automatically at 20 seconds.
- [ ] Check what I said when a compatible desktop recognizer exists. Compare a correct utterance and an intentionally different one; text feedback is explicitly not a pronunciation score. No speech and weak signal get useful guidance.
- [ ] Test a missing recognizer or denied microphone permission; record/replay remains usable if only the recognizer is missing, and failures do not crash the app. Install the speech recognition capability if offered and refresh or restart. A language pack alone may not expose desktop dictation.
- [ ] Discard clears audio and transcription. Change phrase or leave the tab during recording/playback/recognition; no previous audio or result follows to another phrase. Close the app during capture. Confirm there are no persisted recordings or changes to learned markers/review/assessment history.
- [ ] Repeat for Mandarin if a suitable microphone and voice are installed. Check Chinese characters and tone notes display; recognition requires a matching zh-CN desktop recognizer.
- [ ] Recheck existing Learn/Practice/Guide/Voice/Translate workflows and resizing/scaling.

### Automated checks

Core tests cover transcript alignment, punctuation/case, accents, Mandarin characters, omissions, insertions, substitutions and accepted variants. Windows smoke tests use fake microphone/recognition services for deterministic UI lifecycle coverage, and validate the real WAV encoding with synthetic PCM. Physical capture/playback and installed French/Mandarin dictation must be accepted on the user's PC; CI has no microphone or matching language-pack guarantee.

### Remaining

Real phoneme-level and Mandarin lexical tone feedback, alternative local recognition backend for unsupported desktop engines, richer course curriculum and conversational pronunciation practice.

## Phase 3B — Local Whisper recognition and engine comparison

User reported Windows speech badly misrecognizing Bonjour and longer French speech, while Google Translate on his Pixel 6 recognized Bonjour. Phase 3B adds Whisper.net 1.9.6 with Vulkan/CPU runtimes. The model and engine are explicit choices; Windows Speech remains the backwards-compatible default. Medium multilingual is the recommended model (1.53 GB); Base, Small and Large v3 are also offered. Downloads are explicit, streamed, size- and SHA-256-verified from pinned whisper.cpp artifacts. A failure/cancellation cannot replace an existing verified model. Models are cached under the application's local data directory, not in source or progress; no speech is transmitted over the internet. Recognition preferences persist in the existing JSON via additive settings.

Whisper runs in an isolated copy of the app's executable in worker mode with a bounded in-memory WAV pipe and isolated runtime selection. Force CPU by unchecking GPU; GPU mode prefers Vulkan with CPU fallback/retry and permits device index selection. The native runtime is loaded per worker; errors/crashes/timeouts are returned to the UI without losing the recording, and cancellation kills the worker. GPU index is the Vulkan device index, not guaranteed to equal Windows Task Manager's numbering. Automatic GPU selection does not prove actual GPU execution.

Compare both uses the very same clip with Windows and Whisper and shows separate transcripts, runtime detail and elapsed time. Both are unprompted, with a specified recognition language, no expected-phrase bias, no translation mode, no score, and no change to learning history. Even Whisper can hallucinate or miss short utterances; a matching transcript does not establish accurate phonemes or tones.

### Phase 3B manual acceptance

- [ ] Update, open Pronunciation, select Whisper and Medium, Download / repair, wait for verification. Confirm cancellation and retry work; no model is downloaded until explicitly requested.
- [ ] Record Bonjour and check with Whisper. Inspect recognized text and replay the same clip. Try Compare both if Windows recognizer is installed; both results should be labelled separately.
- [ ] Change model to Small or Base, if desired, and try a second download. Try GPU and CPU separately, and select another Vulkan device index if needed. Watch Task Manager for actual GPU execution; errors or CPU retries should be visible.
- [ ] Speak alternative phrases and silence; do not trust correct transcript as a pronunciation grade. Compare French and Mandarin.
- [ ] Cancel check, change phrase or leave the tab; stale results must not follow. Check that changing engine/model keeps the clip but navigating/discarding clears it.
- [ ] Restart and confirm selected recognition settings and prior progress are retained. Actual native model inference/GPU, full download and device compatibility require manual verification on the user's machine.

## Phase 3C — Persistent Whisper worker and latency diagnostics

User confirmed Large v3 recognised Bonjour twice (19.1s, 9.0s), and Medium twice (4.6s, 4.2s). Both timings previously included process startup, full SHA-256 verification, native model creation and inference. The worker now accepts sequential, length-bounded WAV messages for the life of the session. It verifies and holds the read-only model once, reuses the Whisper factory and same-language processor, and shows separate verification, model loading, processor setup and inference timings. The result heading still shows end-to-end check time, including startup, IPC or fallback. Language changes rebuild only the processor; no expected phrase or previous utterance is supplied as a prompt (no-context processing). The worker still runs in an isolated process; a cancelled/timed-out/crashed worker is terminated and recreated on demand. If the requested GPU fails, a successful CPU retry stays warm for that selection until release or a settings change.

The Pronunciation tab now has **Detect GPUs**, a named device dropdown, **Release model**, and **Keep loaded outside tab**. Detection runs in a separate bounded probe and reads the bundled ggml Vulkan backend's device descriptions and indices, not Task Manager or raw DXGI enumeration. The selected index is retained, and manual Vulkan indices remain available when detection fails or finds no devices. Names identify the requested device, not proof that inference used it; the runtime label and Task Manager should be checked separately. Default behavior retains the model while practicing (including new recordings, phrase navigation, and Whisper/Compare mode switches), releases it when leaving Pronunciation, and releases on model/GPU changes, Windows-only mode, repair/download, or app close. Keep loaded outside tab retains an idle worker until explicit release, settings change or exit; recordings/results are still cleared when leaving. Preference migration is additive and defaults to release outside the tab.

### Phase 3C manual acceptance

- [ ] Update and open Pronunciation. Confirm the pre-existing Medium and Large v3 models and recognition settings remain.
- [ ] Select Whisper, Medium, GPU enabled, and Detect GPUs. Verify the RTX 3080 and RTX 3060 are named if the backend exports are available. Select one and check Task Manager to confirm actual GPU activity. If detection fails, confirm the old numeric index choices work.
- [ ] Record Bonjour once. Check it repeatedly without changing settings. First check should show verification/load/setup/inference; subsequent checks should show 'Model: reused' and only inference time (plus setup if language changes).
- [ ] Try another phrase and a longer sentence; subsequent checks should reuse the model, while results should contain only the current recording's speech. Switch course language and verify processor setup is repeated, not model verification/load.
- [ ] Click Release model; verify GPU memory is released and recording remains. Recheck and confirm a cold load. Switch model or GPU; check the same recording, and confirm a new worker loads.
- [ ] Cancel a cold load or inference; confirm recovery on next check and no stale result. With GPU unavailable, verify successful CPU retry remains warm, or clear diagnostic if both fail.
- [ ] Leave Pronunciation with Keep loaded outside tab unchecked; confirm worker exits. Check the option and repeat; confirm idle worker remains, but old audio/results do not. Close app; confirm worker exits regardless of preference.
- [ ] Recheck comparison mode, existing review history and prior progress; inspect layout at your display scaling.

Hardware-free tests cover framing and repeated actual worker handshakes in one process, cancellation, explicit termination, model verification errors, fake GPU identification and UI lifecycle/settings. Actual native inference latency, backend exports and dual-GPU compatibility require testing on the user's machine. No phoneme, tone or pronunciation score has been added.

### Phase 3C user acceptance

User confirmed both RTX 3080 and RTX 3060 correctly appear by name. Medium warm inference on the RTX 3080 was 0.541s, CPU 4.371s; RTX 3060 initially had anomalous slow runs but subsequently recognised new audio in 0.7–0.8s and after several minutes idle in 0.661s. No CUDA backend or deeper backend diagnostics added at this point; the stable Vulkan performance is adequate. The new speech-practice area includes Sound Lab, so the persistent worker remains available when switching directly between Pronunciation and Sound Lab. The default still releases it when leaving both workspaces.

## Phase 4A — Local acoustic comparison (Sound lab)

New **Sound lab → Sound coaching** tab follows the current Learn phrase or a selected drill. It uses the existing microphone/capture/playback service and selected Windows desktop voice/normal rate. A reference is synthesized into 16 kHz mono PCM memory, and the same cached reference is used for playback and analysis. A missing/incompatible voice leaves learner-only measurement available. No web audio, recording, transcript or acoustic trace is uploaded. Input length remains bounded to 20 seconds; cancellation and versioned UI updates reject old work when leaving/switching tasks. One capture/playback/analysis operation across the two speech tabs at a time.

The local analysis measures sustained energy boundaries, active-audio duration, internal quiet gaps, approximate voiced fundamental frequency, robust pitch range and relative contour. A YIN-style normalized difference function (55–500 Hz, with periodicity gate) rejects weakly periodic frames, preserves unvoiced gaps and smooths isolated pitch jumps. The chart overlays reference and learner relative pitch (centred on each clip's median) and normalized energy against each clip's own time span. It is **not** forced alignment, syllable counting, phone recognition, pitch matching across speakers, or a pronunciation score. Energy boundaries can include background sounds or breath. **Check words** independently uses the saved Windows/Whisper/Compare setting and the same clip, while preserving sound measurements. It does not prompt recognition with the expected answer.

## Phase 4B — Targeted sound and tone coaching

Added fourteen original French and Mandarin sound/phrase sets including close oral vowels, nasal vowels, voicing contrasts, French r/l, liaison, the four Mandarin tones on ma and tang, Mandarin initial/final contrasts, and connected-tone context. Each sound has a real word/character, IPA or pinyin where applicable, English meaning and explicit practice cue. The oral-vowel drills optionally estimate two spectral resonances from stable central voiced LPC frames (with uncertainty gating); these are exploratory F1/F2 measurements, not a diagnosis of tongue position, nor a phone-level accuracy score. Speaker anatomy, synthesized voices, voicing and noise affect estimates. The isolated Mandarin tone drills report a broad observed pitch trend only when sufficiently voiced, with qualitative coaching and third-tone contextual caveats. No isolated-tone judgement is applied to phrases with sandhi.

## Phase 4C — Ear training and targeted sound reviews

Sound lab → Ear training plays a hidden reference from the chosen contrast set and offers all set members as randomized answer choices. The learner must successfully listen before submitting; replay and skip do not score, and errors reveal the heard sound and a targeted cue. **Practise heard sound** opens that target in Sound coaching. Due & new mode schedules incorrect sound identification for a 10-minute retry, correct answers for the existing 1–60 day intervals, without changing learned flags, phrase/vocabulary reviews or lesson assessments. Full-set practice is also available. Only the separate listening-review history is persisted; no microphone audio, pitch traces or automatic pronunciation grades are stored.

### Phase 4 manual acceptance

- [ ] Update, enter Sound lab → Sound coaching with Learn on French Bonjour. Confirm text/meaning/cue follow Learn. Listen Reference, record, compare sounds. Confirm two traces, active durations and pitch estimates; reference playback matches the analysed reference.
- [ ] Compare a new recording; change phrase/drill target; ensure old recording/result disappears on target change. Check words using the previously selected Whisper model; acoustic measurements remain independent from transcript. Switching directly between speech tabs retains the idle worker; leaving both releases it unless Keep loaded outside practice is checked.
- [ ] Select French lit/lu/loup and nasal/voicing drills. Listen and repeat. Check that resonance estimates are provided only when appropriate and reliable; no result is also valid. Try a quiet/noisy clip; analysis should withhold uncertain measurements.
- [ ] Select Mandarin in Learn, Sound lab → ma or tang isolated tone sets. Try deliberately level/rising/falling/dipping pitch; inspect traces and descriptive trend. Tone 3 should explain contextual low/falling variation. Phrase-tone sets must not classify isolated tones.
- [ ] In Ear training choose a contrast set, Start / next. No answer before listening; replay the reference; submit correct and incorrect answers. Review history and due counts update separately. Use Practise heard sound to open the corresponding coaching target. Skip without grading. Uncheck Due & new only for extra practice.
- [ ] Cancel reference generation/playback/record/analysis or navigate to another tab mid-operation. No late results or stale audio. Restart, confirm sound listening schedules persist and previously learned phrases, reviews, assessments, recognition/voice settings remain.
- [ ] Check the Sound Lab layout at your DPI. Real microphone/TTS and tone/formant behaviour on your voice require manual verification; automated tests use bounded synthesized signals and fake audio/reference services rather than claiming human speech accuracy.

Sources for original coaching cues and pitch methodology: University of Texas Français interactif (close vowel contrasts), Michigan State University Elementary Chinese I (Mandarin tones), Politzer-Ahles/Zhang (third-tone sandhi), de Cheveigné & Kawahara (YIN, DOI 10.1121/1.1458024). 

## Phase 4D — Personal vowel contrast map

The oral-vowel sets now collect approximate F1/F2 medians from up to three most recent reliable **independent** recordings per prompted item. Rechecking the same recorded clip cannot create a second trial. The My vowel map plot uses a conventional high-to-low F2 axis and low-to-high F1 axis, with only the learner's measurements (not comparisons against another speaker's anatomy). Compare lit/lu/loup, si/su/sous or Mandarin lù/lǜ. The summary offers a cautious within-speaker contrast suggestion only after at least two reliable takes of both front-rounded and back-rounded targets. Wide within-target variation suppresses directional advice. Prompt identity is not detected pronunciation; overlapping measurements may reflect noise, neighbouring sounds or limitations. Reset vowel map, change group, or leave Sound Lab to clear all session-only measurements. This is not a calibrated phoneme classifier.

Manual acceptance: in French lit/lu/loup, record and compare two separate takes each of lu and loup. Check My vowel map and the summary, recheck the same recording (count must not increase), change to another item in the group (other points remain), then Reset vowel map (clip stays). Estimates may be withheld for short/noisy/non-steady audio; don't infer wrong pronunciation from no point.

## Phase 5A — Expanded practical beginner curriculum

Appended four new lessons to both French and Mandarin: Travel and transport, Shopping and clothes, Daily routines and plans, Clarification and learning. The courses now contain 10 lessons and 80 phrases each, 60 vocabulary entries each and 20 grammar points each (160 phrases, 120 vocabulary entries and 40 grammar points total). Original first six lessons, phrase/vocabulary IDs and content remain unchanged. New Mandarin notes include pinyin; both courses use the existing written, listening, flashcard, assessment and spaced-review systems. New lessons are not marked learned automatically.

Manual acceptance: after updating, confirm previously studied lessons and progress remain and the 4 new lessons appear at the bottom of each course. Open Travel and transport and Clarification and learning, play Listen/Slow and Google voice, try writing and vocabulary activities, view the grammar guide and complete a lesson assessment. Existing progress/review files should load without migration or reset.

Automated Phase 4 build passed on Windows including real desktop SAPI synthesis to memory (Microsoft David Desktop), generated-signal pitch/resonance tests, fake reference and microphone UI tests, and persistence. Real French/Mandarin reference quality, learner measurements, UI layout and warm GPU inference remain user-machine acceptance tests.


## Phase 5B — Recording interaction and guided conversation practice

User confirmed the Phase 4/5A features work and requested one Record/Stop control rather than separate buttons, plus a shortcut. The Record button is now a red Stop toggle during capture in Pronunciation, Sound coaching, and Conversation; Ctrl+R follows the active workspace and ignores key auto-repeat. Finishing is disabled while the clip finalizes. The cancellation control for non-capture operations remains available; Ear training uses its existing Cancel audio. No recognizer, additional model download or voice pack is required merely to record.

Added six original scripted scenarios (three per course, four turns each; 24 learner reply turns total) around introductions, cafés and railway directions. The new Conversation workspace plays partner speech with normal/slow course voice, offers an optional translation and an English reply goal, and supports a typed reply or explicit capture/replay/transcription using the existing local recognizers. Transcript options remain labelled by engine, are editable before checking, and never automatically submit an answer. A correct first exact-variant reply counts one point; a retry or revealed example resolves the turn without a first-try point. Completed sessions save independent per-course/scenario latest/best totals and completion counts. No recordings, text replies or transcripts are saved. Navigation abandons an incomplete session, cancels in-flight operations and rejects stale results. Shared microphone operation gating and worker retention now span all three speech workspaces.

### Phase 5B manual acceptance

- [ ] In Pronunciation and Sound lab → Sound coaching, click Record; verify the same control becomes red Stop, then click it to finalize and enable replay/check. Repeat with Ctrl+R, including holding it down. After 20 seconds the clip should finalize automatically. Ctrl+R should not record in Learn, Translate, Practice, Voices, Guide or Ear training. Cancel playback/analysis separately; navigate during capture and verify no abandoned recording survives.
- [ ] Select French in Learn → Conversation → At a café → Start / restart. Listen at both rates, Show meaning, record your response, transcribe with your existing Whisper configuration and use/edit the transcript. Verify Check reply is a separate explicit action. Answer some turns correctly, retry a miss, reveal an example and listen, then finish. Check first-try count, history, and that existing course progress is unchanged.
- [ ] Restart the application, verify the conversation history persists. Start another scene; leave during record or recognition and return. Confirm no stale transcript/reply or incomplete session count; model retention should match the saved preference.
- [ ] Switch courses in Learn to Mandarin; verify the Mandarin partner prompts, answer variants and history are independent. Try typing with the Windows Chinese IME. With no mic or recognizer, typing and reference playback still work.
- [ ] Inspect the updated recording controls and Conversation layout at your normal display scaling. Real microphone, target-language voice quality, GPU model reuse and shortcut behavior with focused controls need user-machine verification; automated Windows UI tests use injected devices/recognizers and test the shortcut routing.

Conversation is a curated role-play using exact expected variants, not free-form AI dialogue, semantic evaluation, pronunciation scoring, or evidence of fluency. Future development can broaden scenarios, add grammar/recall practice and personalized revision planning.
