# راهنمای تصویری Web Immortal Guards PC

نسخهٔ **Setup** یا **Portable ZIP** را از [صفحهٔ انتشارها](https://github.com/ITHENOA/WebImmortalGuards-PC/releases) بگیر. هر دو به [.NET 8 Desktop Runtime برای Windows x64](https://dotnet.microsoft.com/download/dotnet/8.0) نیاز دارند. برای نسخهٔ پرتابل، ZIP را کامل استخراج کن و `WebImmortalGuards-PC.exe` را اجرا کن.

## ۱. روشن کردن پراکسی از tray

1. کنار ساعت ویندوز، آیکن طلایی **PC** را پیدا کن. اگر پنهان است، فلش **˄** را بزن.
2. روی آیکن راست‌کلیک کن. اگر **Stopped** می‌بینی، **Start proxy** را بزن. وقتی **Running** است، آدرس و پورت واقعی را بالای منو می‌بینی.
3. برای تغییر پورت، **Set port…** را بزن و **Save** کن. پورت پیش‌فرض `4525` است. اگر تغییرش دادی، پورت کلاینت را هم به‌روز کن.
4. **Stop proxy** اتصال را متوقف می‌کند و آیکن در tray می‌ماند. **Exit** برنامه را کامل می‌بندد.

![فلش نمایش آیکن‌های پنهان](images/tray-overflow.png) ![آیکن طلایی PC در tray](images/tray-icon.png) ![منوی برنامه و گزینه‌های اتصال و کپی](images/tray-menu.png)

![پنجره تنظیم پورت پراکسی](images/set-port.png)

پورت `14526` در عکس tray فقط یک نمونه است. در کلاینت، عددی را بزن که tray روی سیستم خودت نشان می‌دهد.

## ۲. وارد کردن در v2rayN

1. در منوی tray، **Copy v2rayN config** را بزن.
2. در پنجرهٔ اصلی v2rayN، از منوی **Configuration** گزینهٔ **Import Share Links from clipboard** را بزن.
3. پروفایل تازه را فعال کن. برای بررسی اتصال، روی همان پروفایل راست‌کلیک کن و **Test real delay** را بزن. برای مقصد تست می‌توانی از `https://www.google.com/generate_204` استفاده کنی.

![گزینه وارد کردن کانفیگ از کلیپ‌بورد در v2rayN](images/v2rayn-import.png)

**اگر لینک وارد نشد**، اول **Copy Xray outbound JSON** را از tray امتحان کن و دوباره از منوی v2rayN وارد کن. اگر نسخهٔ کلاینتت JSON را از کلیپ‌بورد نمی‌پذیرد، با **Save Xray config…** فایل بگیر و آن را به‌عنوان **Add a custom configuration** با هستهٔ Xray وارد کن.

![گزینه افزودن فایل کانفیگ سفارشی در v2rayN](images/v2rayn-custom.png)

**روش دستی** هم هست. از منوی **Configuration** گزینهٔ **Add [HTTP]** را بزن. آدرس را `127.0.0.1` و پورت را همان عدد روی منوی tray بگذار. نام کاربری و رمز را خالی بگذار و **TLS اتصال به پراکسی** را فعال نکن. سپس **Confirm** را بزن.

![گزینه افزودن سرور HTTP در v2rayN](images/v2rayn-add-http.png)

![نمونهٔ فیلدهای سرور HTTP در v2rayN](images/v2rayn-http-fields.png)

## ۳. استفاده در مرورگر یا کلاینت دیگر

| فیلد | مقدار |
| --- | --- |
| نوع پراکسی | HTTP |
| آدرس | `127.0.0.1` |
| پورت | عدد بالای منوی tray، پیش‌فرض `4525` |
| نام کاربری، رمز و TLS پراکسی | خالی یا خاموش |

اگر برنامه یک آدرس کامل می‌خواهد، **Copy HTTP proxy URL** را از tray بزن. خروجی شبیه `http://127.0.0.1:4525` است.

در Firefox، در تنظیمات عبارت **Proxy** را جست‌وجو کن، **Configure proxy** و بعد **Manual proxy configuration** را بزن. آدرس و پورت را در **HTTP Proxy** وارد کن و **Also use this proxy for HTTPS** را تیک بزن. [راهنمای تصویری Firefox](https://support.mozilla.org/en-US/kb/connection-settings-firefox)

پراکسی و کلاینت باید روی همان کامپیوتر باشند. این پراکسی اتصال مقصد HTTPS روی پورت `443` را پشتیبانی می‌کند.

## بررسی سریع اتصال

در PowerShell بزن. اگر پورتت فرق دارد، عدد را عوض کن.

```powershell
curl.exe --proxy http://127.0.0.1:4525 --max-time 25 -I https://www.google.com/generate_204
```

`204 No Content` یعنی درخواست HTTPS از پراکسی عبور کرده است. اگر این تست موفق است ولی Real Delay خطا می‌دهد، پورت، نوع HTTP و مقصد تست را در v2rayN بررسی کن.
