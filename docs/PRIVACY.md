# Privacy

GPT Voice Windows has no project-operated server or analytics. When you stop a recording, its audio goes over HTTPS to ChatGPT for transcription. ChatGPT handles that audio according to your account settings and OpenAI policies.

| Data | Where it goes |
| --- | --- |
| Recording | App memory during capture and transcription. A failed request can keep the recording in memory for Retry. |
| ChatGPT session | The file-backed Codex session. The browser and Codex handle sign-in and renewal. |
| Transcript | The destination app, the Windows clipboard, and local history for successful dictation. |
| Settings and history | `%LOCALAPPDATA%\GPT Voice Windows` on this PC. |
| Optional Codex helper | If needed, downloads from OpenAI’s Codex GitHub Releases when you select **Sign in with ChatGPT**. |

Practice transcripts appear only in the practice field. Failed and canceled recordings stay out of history. History stores transcript text, its time, and the known destination app. Use **History** to delete individual transcripts or clear the list.

For automatic paste, the app tries to restore the original clipboard after sending Ctrl + V. It preserves clipboard changes made during the recording or paste. Windows clipboard history and sync follow your Windows settings.

Uninstall removes the app and its downloaded helper. To remove local transcripts and preferences afterward, delete `%LOCALAPPDATA%\GPT Voice Windows`. The shared Codex session remains available to Codex.
