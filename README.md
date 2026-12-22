# Web Immortal Guards PC

Unofficial Windows rewrite inspired by [Web Immortal Guards](https://github.com/mahdisml/WebImmortalGuards). This is an experimental release.

## Install and use

Run the Windows x64 setup from Releases. It installs for your Windows user and adds a Start menu shortcut and an uninstall entry. Close any running portable copy before starting the installed app so it can use port 4525.

The program listens at `127.0.0.1:4525`. Set your browser's HTTP proxy for HTTPS or add an HTTP server in v2rayN with this address and port. Leave proxy TLS and authentication off. The proxy accepts HTTP CONNECT to destination port 443. Websites still see your public IP. DNS queries go to Google Public DNS over HTTPS with Cloudflare as a fallback.

## Build

On Windows x64 with the .NET 8 SDK and Inno Setup 6.7 or later, run:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=None -o payload
ISCC.exe Setup.iss
```
