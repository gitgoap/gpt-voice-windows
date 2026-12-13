# GPT Voice Windows

[Download for Windows](../../releases/latest/download/GPT-Voice-Windows-Setup.exe) · [Privacy](docs/PRIVACY.md) · [MIT license](LICENSE)

ChatGPT dictation from the Windows notification area. Hold a shortcut while you speak. Release it to send the recording to ChatGPT and put the transcript in your active text field. Use it with T3 Code, Codex CLI, your editor, or another app. You decide when to submit the text.

GPT Voice Windows is a Windows port of [GPT Voice for Mac](https://github.com/entropyconquers/gpt-voice). It reuses your ChatGPT sign-in through Codex. You can get started without an API key.

> This is an independent project. It uses a private ChatGPT transcription endpoint. Access and limits can vary by account, and the endpoint can change.

![GPT Voice Windows settings with ChatGPT sign-in, microphone controls, and the dictation shortcut](docs/settings.png)

## Install

You need 64-bit Windows 10 22H2 or Windows 11, a microphone, internet access, and a ChatGPT account with access to transcription.

1. Download **GPT-Voice-Windows-Setup.exe** from [Releases](../../releases/latest). Open it and select **Install**, then **Finish**. Setup installs for your Windows user without administrator access.
2. If GPT Voice finds your Codex session, it shows **Connected through Codex**. Otherwise, select **Sign in with ChatGPT** and finish in your browser. The app fetches OpenAI’s Codex sign-in helper automatically if needed.
3. If Windows blocks microphone access, select **Microphone settings** and enable **Microphone access** and **Let desktop apps access your microphone**. Select **Try a recording** to practice.

The installer is unsigned. Windows may show a SmartScreen prompt when you open it.

To update an existing copy, quit GPT Voice Windows from the tray and run the new installer.

## Use GPT Voice

1. Put the cursor where you want the text.
2. Hold **Ctrl + Alt + Space** while you speak.
3. Release the shortcut. GPT Voice sends the audio to ChatGPT automatically.

The pill shows input level and elapsed time, and you can cancel from it while recording or transcribing. For manual paste, turn off **Paste automatically** in Settings, then press **Ctrl + V** after recording. Use **Copy last transcript** from the tray if automatic paste is unavailable or the clipboard changed.

To use a different key combination, open GPT Voice from the tray and select **Settings → Change shortcut**. Press the new combination to save it, then use **Test shortcut** to confirm it works. Turn off **Hold to talk** if you prefer pressing once to start and again to transcribe.

In Settings you can choose System, Light or Dark appearance, select one of seven accent colors, or move the pill to the bottom of the screen. Recording sounds and launch at sign-in are optional and start off.

**History** shows successful transcriptions, their times, and the destination app when Windows can identify it. You can copy or delete an entry or clear all history.

## Build from source

Open PowerShell in a local checkout. The app uses the .NET Framework already included with the supported versions of Windows.

~~~powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
~~~

Run `dist\GPTVoiceWindows.exe`. To build the installer, install [Inno Setup](https://jrsoftware.org/inno-setup/downloads) and run this command.

~~~powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Installer
~~~

The installer is `dist\GPT-Voice-Windows-Setup.exe`. When publishing, add this file to a GitHub Release to activate the download link at the top. Change `VERSION` before building the next release.

## Questions

**Which transcription model does it use?** GPT Voice sends audio to ChatGPT’s dictation service. OpenAI selects the speech-to-text model on its servers and does not publish an exact model name for this endpoint. [OpenAI’s dictation FAQ](https://help.openai.com/en/articles/12168547-voice-dictation-faq)

**Does it work with every ChatGPT plan?** Access depends on the account and the transcription service. Audio is sent to ChatGPT, so dictation requires internet access.

**Does Codex need to be open?** The app uses Codex for browser sign-in and session renewal. It supports the shared file-backed ChatGPT session in `%USERPROFILE%\.codex\auth.json` or the directory set by `CODEX_HOME`.

**Why did it copy instead of paste?** Windows can block paste into an app running as administrator. The destination may also have changed. Use **Ctrl + V** or **Copy last transcript** from the tray.

**How do I uninstall?** Open **Settings → Apps → Installed apps** (or **Apps & features** on Windows 10), find **GPT Voice Windows**, and choose **Uninstall**.

## Project

The Windows port is [MIT licensed](LICENSE) and carries the original copyright notice.
