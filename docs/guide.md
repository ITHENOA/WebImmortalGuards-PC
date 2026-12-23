# Illustrated setup guide

Download **Setup** or the **Portable ZIP** from [Releases](https://github.com/ITHENOA/WebImmortalGuards-PC/releases). Both require the [Microsoft .NET 8 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/download/dotnet/8.0). For the portable version, extract the entire ZIP and run `WebImmortalGuards-PC.exe`.

## 1. Start the proxy from the system tray

1. Find the gold **PC** icon by the clock. If it is hidden, click the **˄** overflow arrow.
2. Right-click the icon. If it shows **Stopped**, select **Start proxy**. The first line shows the address and port when the proxy is **Running**.
3. To change the port, choose **Set port…** and **Save**. The default is `4525`. Update your client after a port change.
4. **Stop proxy** leaves the tray app open. **Exit** closes it.

![Tray overflow arrow](images/tray-overflow.png) ![Gold PC icon in the system tray](images/tray-icon.png) ![Tray menu with proxy controls and export options](images/tray-menu.png)

![Proxy port settings dialog](images/set-port.png)

The tray screenshot uses `14526` as an example. Use the port your own tray shows.

## 2. Import in v2rayN

1. Select **Copy v2rayN config** in the tray.
2. In v2rayN, open **Configuration → Import Share Links from clipboard**.
3. Activate the new profile. Right-click it and select **Test real delay**. Use `https://www.google.com/generate_204` as the test URL when comparing with the direct check below.

![Import Share Links from clipboard in v2rayN](images/v2rayn-import.png)

If the link is rejected, try **Copy Xray outbound JSON** and import from the clipboard again. If your client supports file import, choose **Save Xray config…** in the tray and import the saved JSON using **Add a custom configuration** with the Xray core.

![Add a custom configuration in v2rayN](images/v2rayn-custom.png)

For manual setup, choose **Configuration → Add [HTTP]**. Set the address to `127.0.0.1` and the port to the number shown in the tray. Leave authentication blank and proxy TLS disabled. Click **Confirm**.

![Add an HTTP server in v2rayN](images/v2rayn-add-http.png)

![Example HTTP server fields in v2rayN](images/v2rayn-http-fields.png)

## 3. Use a browser or another client

| Setting | Value |
| --- | --- |
| Proxy type | HTTP |
| Host | `127.0.0.1` |
| Port | The tray port, `4525` by default |
| Proxy authentication and TLS | Leave empty or off |

For apps that accept a full proxy address, choose **Copy HTTP proxy URL**. It copies an address like `http://127.0.0.1:4525`.

In Firefox, search Settings for **Proxy**, open **Configure proxy**, and choose **Manual proxy configuration**. Fill in **HTTP Proxy** and check **Also use this proxy for HTTPS**. [Firefox's illustrated settings guide](https://support.mozilla.org/en-US/kb/connection-settings-firefox)

Run the proxy and client on the same computer. The proxy handles HTTPS destinations on port `443`.

## Check the connection

Run this in PowerShell, replacing `4525` if you changed the tray port:

```powershell
curl.exe --proxy http://127.0.0.1:4525 --max-time 25 -I https://www.google.com/generate_204
```

`204 No Content` confirms that the HTTPS request passed through the proxy. If this succeeds and Real Delay fails, check the v2rayN profile's port, HTTP proxy type, and test URL.
