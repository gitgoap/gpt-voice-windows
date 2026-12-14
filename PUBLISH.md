# Publish GPT Voice Windows

The Windows app, README, and static website share one repository. The website lives in `docs/` and deploys directly from a branch.

## GitHub Pages

1. Create a public GitHub repository and push this project to its `main` branch. For a new repo, leave the README, license, and `.gitignore` options blank so you can push the existing history.
2. In the repository, open **Settings → Pages**.
3. Under **Build and deployment**, set **Source** to **Deploy from a branch**.
4. Select **main** and **/docs**, then choose **Save**.
5. When deployment finishes, open **Settings → Pages** and select **Visit site**. For this repo the address is [gitgoap.github.io/gpt-voice-windows](https://gitgoap.github.io/gpt-voice-windows/).

The website builds directly from the checked-in HTML, CSS, JavaScript, and assets. When publishing a fork to a different address, update its download, repository, and canonical links in `docs/index.html`, and the links in the README.

## Release an installer

1. Bump `VERSION`, run `build.ps1 -Installer`, and push the release commit.
2. In GitHub, open **Releases → Draft a new release**.
3. Create a version tag such as `v0.2.0` on `main` and enter a release title.
4. Attach `dist\GPT-Voice-Windows-Setup.exe` and keep the filename unchanged so the website and README can download it.
5. Publish the release and test the **Download for Windows** button.

## Sign Windows releases

With a publicly trusted code-signing certificate in your Windows Current User certificate store and SignTool from the Windows SDK, run the following command.

~~~powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Installer -SigningThumbprint YOUR_CERT_THUMBPRINT -SignTool 'C:\path\to\signtool.exe'
~~~

The build signs the app before packaging, signs the installer, and verifies both signatures and timestamps. SmartScreen can still warn about signed downloads while they build reputation. [Microsoft’s SmartScreen guidance](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation)

[GitHub Pages documentation](https://docs.github.com/en/pages/getting-started-with-github-pages/configuring-a-publishing-source-for-your-github-pages-site) · [GitHub Releases documentation](https://docs.github.com/en/repositories/releasing-projects-on-github/managing-releases-in-a-repository)
