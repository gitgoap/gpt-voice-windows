# GPT Voice Windows

**ChatGPT dictation from the Windows system tray.** Hold a shortcut while you speak, then release it. Your words appear at the cursor in your editor, terminal, chat, or another Windows app. You decide when to send the text.

[**Download the installer**](https://github.com/gitgoap/gpt-voice-windows/releases/latest/download/GPT-Voice-Windows-Setup.exe) · [Website and interactive demo](https://gitgoap.github.io/gpt-voice-windows/) · [Releases](https://github.com/gitgoap/gpt-voice-windows/releases)

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/assets/appearance-dark.png">
    <img src="docs/assets/overview-light.png" width="820" alt="GPT Voice Windows showing the sidebar, ChatGPT sign-in, microphone settings, and practice">
  </picture>
</p>

## Install

**Requirements** — 64-bit Windows 11 or Windows 10 22H2, a microphone, internet access, and a ChatGPT account with access to transcription.

**Install GPT Voice Windows directly.** Codex Desktop and Codex CLI are optional.

1. Download **GPT-Voice-Windows-Setup.exe**. Open it and select **Install**, then **Finish**. Setup installs for your Windows user.
2. If GPT Voice finds an existing file-backed Codex session, it can reuse it. Otherwise, select **Sign in with ChatGPT**. GPT Voice downloads OpenAI’s sign-in helper if needed, then opens your browser to finish signing in.
3. Select **Try a recording** in **Overview**. If Windows blocks recording, open **Microphone settings** and enable microphone access for desktop apps.

To update, run the new setup file. Select **Yes** to close and remove the older version, then select **Install** to finish the update. Setup keeps your preferences, transcript history, and sign-in. The installer is unsigned, so Windows may show a SmartScreen prompt.

## Dictate

1. Put the cursor in the text field you want to use.
2. Hold **Ctrl + Alt + Space** and speak.
3. Release the keys. GPT Voice sends the audio to ChatGPT and pastes the transcript when it’s ready.

Use **Shortcut → Change shortcut** to choose your keys and **Test shortcut** to check them. Turn off **Hold to talk** to press once to record and again to transcribe.

If you prefer manual paste, turn off **Paste automatically into the active app** and use **Ctrl + V**. With automatic paste on, GPT Voice can insert text directly into the original field when the clipboard is busy or changes during recording. **Ready to copy** means the transcript is saved and automatic insertion or copying was unavailable. Use **Copy last transcript** from the tray or copy it from **History**.

<details>
<summary>See the shortcut settings</summary>

<img src="docs/assets/shortcut-light.png" width="820" alt="The Shortcut page in GPT Voice Windows, showing Change shortcut, Test shortcut, hold-to-talk, and automatic paste">

</details>

## Tray, appearance, and history

- The recording bar shows your input level and elapsed time. You can stop or cancel from the bar.
- Choose System, Light, or Dark, pick one of seven accents, and set the bar at the top or bottom of the screen.
- Recording sounds and launch at Windows sign-in are optional.
- **History** keeps successful transcripts on your PC. Copy or delete an entry, or clear the list.

## About transcription

GPT Voice Windows is an independent port of [GPT Voice for Mac](https://github.com/entropyconquers/gpt-voice). It uses ChatGPT’s private dictation endpoint through your Codex sign-in. Access can vary by account and the endpoint can change.

ChatGPT selects the speech-to-text model server-side. OpenAI’s public docs leave the exact model name for this endpoint unspecified. [OpenAI’s dictation FAQ](https://help.openai.com/en/articles/12168547-voice-dictation-faq)

Recorded audio goes to ChatGPT. Successful transcripts are saved locally and the browser demo uses sample text with the microphone off. [Privacy notes](docs/PRIVACY.md)

## Build from source

Open PowerShell on 64-bit Windows. The app uses the .NET Framework already included with supported Windows versions.

~~~powershell
git clone https://github.com/gitgoap/gpt-voice-windows.git
cd gpt-voice-windows
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
~~~

Run `dist\GPTVoiceWindows.exe`. To build setup, install [Inno Setup](https://jrsoftware.org/inno-setup/downloads) and run the following command.

~~~powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Installer
~~~

The installer is `dist\GPT-Voice-Windows-Setup.exe`. The static site lives in `docs/` and can be opened locally or served over HTTP. [Release and GitHub Pages instructions](PUBLISH.md)

## License and credit

The original Windows-port work is available under the [GPT Voice Windows Attribution License](LICENSE). When sharing a covered copy or adaptation, including one made with an AI agent, give this credit where recipients can see it.

> GPT Voice Windows by gitgoap — https://github.com/gitgoap/gpt-voice-windows

Put the credit in the README, accompanying documentation, an About or Credits screen, or the page offering the copy. For shared code excerpts, put it alongside the code. Keep the license and the [upstream and third-party notices](THIRD_PARTY_NOTICES.md).

The underlying GPT Voice project is MIT licensed. Earlier releases of this Windows port, including [v0.2.0](https://github.com/gitgoap/gpt-voice-windows/releases/tag/v0.2.0), were distributed under MIT and can still be used under those terms.
