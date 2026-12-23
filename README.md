# Web Immortal Guards PC

Unofficial Windows rewrite inspired by [Web Immortal Guards](https://github.com/mahdisml/WebImmortalGuards). This is an experimental release.

The PC icon adapts the original Android launcher artwork by Mahdi Safarmohammadloo. See [the upstream notice](UPSTREAM-NOTICE.txt) for the artwork source and original MIT license.

[Illustrated setup guide](docs/guide.md) · [راهنمای تصویری فارسی](docs/guide-fa.md)

## Install and use

Run the Windows x64 setup from Releases. The small installer requires the [Microsoft .NET 8 Desktop Runtime (Windows x64)](https://dotnet.microsoft.com/download/dotnet/8.0#windowsdesktop-8.0) and offers to open its download page when missing. A portable ZIP is also available for systems that already have that runtime. Setup installs for your Windows user and adds a Start menu shortcut and an uninstall entry. Close any running portable copy before starting the installed app so it can use port 4525.

Start the app and right-click its icon in the Windows system tray (look under the overflow arrow if needed).

- **Start proxy** or **Stop proxy** controls the local listener. **Exit** closes the app.
- **Set port** changes the local listener port and saves it for the next launch.
- **Copy v2rayN config** copies a v2rayN HTTP share link. In v2rayN, press Ctrl+V to import it and select the imported profile. Copy and import again after changing the port, or edit the existing profile.
- If the share link is rejected, try **Copy Xray outbound JSON** with v2rayN's clipboard import. For clients that support custom configuration files, use **Save Xray config** and import the JSON file. The file's inbound uses port 10808, or 10809 if the tray already uses 10808.
- **Copy HTTP proxy URL** copies the address for other clients. For manual entry, use an HTTP proxy at `127.0.0.1` and the configured port. Leave proxy TLS and authentication off.

The proxy accepts HTTP CONNECT to destination port 443. Websites still see your public IP. The proxy mirrors the Android DNS path: IPv4 DNS queries go to RethinkDNS over HTTPS through the local proxy, using the original bootstrap IP. The proxy splits the first tunneled data into up to 300 randomly sized writes, including for its DNS connection. If that DNS transport fails or takes over four seconds, the app retries over certificate-validated TLS to the same pinned RethinkDNS address and uses up to eight writes for the resulting destination connection.

## Build

On Windows x64 with the .NET 8 SDK and Inno Setup 6.7 or later, run:

```powershell
dotnet publish -c Release -r win-x64 --self-contained false -p:DebugType=None -o payload
ISCC.exe Setup.iss
```
