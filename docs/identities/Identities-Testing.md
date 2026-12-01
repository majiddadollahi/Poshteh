# تست‌های ماژول Identities (نتایج واقعی)

تاریخ اجرا: ۲۰۲۶-۱۱-۱۲. ماشین: Windows 11، .NET SDK `10.0.302`، SQL Server 2022 (کانتینر `sql2022`، پورت ۱۴۳۳۰). همه‌ی اعداد حاصل اجرا هستند.

## 1. Solution (`dotnet test Framework/Poshteh.slnx -c Release`)

| پروژه | نتیجه |
|---|---|
| `Poshteh.Core.ApplicationService.Tests` (هسته؛ خط مبنای پیش از کار: ۹۵) | ۱۰۳ موفق، ۰ ناموفق |
| `Poshteh.Identities.Tests` (واحد و Host درون‌حافظه بدون دیتابیس) | ۴۳ موفق |
| `Poshteh.Identities.ArchitectureTests` | ۱۱ موفق |
| `Poshteh.Identities.ContractTests` | ۳ موفق |
| `Poshteh.Identities.IntegrationTests` (با `POSHTEH_IDENTITIES_SQL`) | ۱۷ موفق |
| **جمع** | **۱۷۷ موفق، ۰ ناموفق** |

بدون متغیر `POSHTEH_IDENTITIES_SQL` (مثلاً CI روی Ubuntu) ۱۷ تست یکپارچه با پیام روشن **Skipped** گزارش می‌شوند. هر اجرا دیتابیس جدا می‌سازد و در پایان حذف می‌کند.

> به‌روزرسانی (T7، ۲۰۲۶-۱۱-۱۳): اگر متغیر تنظیم نشده باشد ولی Docker روشن باشد، SQL Server با Testcontainers خودکار بالا می‌آید. Skip فقط وقتی رخ می‌دهد که هیچ‌کدام در دسترس نباشد. CI (`.github/workflows/ci.yml`) با SQL Server به‌صورت Service Container و `POSHTEH_REQUIRE_DATABASES=1` اجرا می‌شود و تست Skip‌شده را خطا حساب می‌کند. این مجموعه اکنون ۲۵ تست دارد که تست‌های امنیتی T1 و T2 را هم شامل می‌شود.

Package Validation (ApiCompat) ۹ پکیج موجود در مقایسه با `10.0.3`: بدون تغییر شکننده.

## 2. ماتریس قالب (`Framework/tools/Test-TemplateMatrix.sh`)

با Feed محلی، Hive جدا برای قالب و Cache جدای NuGet (فهرست قالب‌ها و Cache سراسری کاربر دست نخورد).

| | بدون Identities | با Identities |
|---|---|---|
| پیش‌فرض | `my-app`: موفق (۷ بررسی) | `shop-id`: موفق (۱۴ بررسی) |
| `--ModularMonolith` | `ModMono`: موفق (۷ بررسی) | `mod-id`: موفق (۱۴ بررسی) |

هر خانه: `dotnet new`، Build، Test، اجرای واقعی برنامه و بررسی HTTP. با Identities، برنامه در `Development` روی SQL Server واقعی Migrate شد، `GET /identity/users` پاسخ 401 داد (بسته تا اتصال Auth) و Swagger مسیر `/identity/users` را با Schema `ApiResponse` نشان داد. نمونه‌ی `api/orders` در هر چهار حالت 200.

## 3. سناریوها

| سناریو | وضعیت | شاهد |
|---|---|---|
| A. بدون Identities | **تست‌شده** | ماتریس؛ مقایسه‌ی خروجی با قالب Commitشده (HEAD) در هر دو حالت: تنها تفاوت `PoshtehFrameworkVersion` (10.0.3 → 10.1.0) |
| B. با Identities | **تست‌شده** | نصب از Feed محلی، بارگذاری بدون سورس، کشف Controllerها، Prefix، Swagger با Schema، DI (`ValidateOnBuild`/`ValidateScopes`)، Migration روی SQL Server واقعی، CRUD کامل User/Role/Feature/Access با Scheme آزمایشی |
| C. Contracts | **تست‌شده** | ماژول نمونه فقط با Contracts؛ nuspec `Poshteh.Identities.Contracts` فقط `Core.Contract` و `Core.Domain` |
| D. امنیت | **تست‌شده** | 401 ناشناس، 403 بدون مجوز، Policy تنظیم‌نشده و Policy ناشناخته بسته، نبود Action بدون Policy، Escalation (۴ حالت)، آخرین مدیر (۴ حالت) و حذف هم‌زمان دو مدیر (۸ اجرای پیاپی)، Schemeهای میزبان بدون تغییر |
| E. ارتقا (دو نسخه با دو Migration) | **اجرا نشد** | فقط یک Migration وجود دارد. Bundle روی دیتابیس خالی و اجرای دوم (بدون تغییر) تست شد. پیش از انتشار نسخه‌ای با Migration دوم باید با دو پکیج آزمایشی تست شود |
| F. پوشش مرجع | **ثبت‌شده** | ماتریس [Identities-Implementation.md](Identities-Implementation.md) بخش 6 |
| G. هم‌زیستی پشته | **تست‌شده** | Command ماژول Unit of Work میزبان را Commit نمی‌کند و Command میزبان همچنان می‌کند؛ تعداد Behaviorها همیشه ۴؛ پکیج نصب‌شده بدون ثبت: 404 و بدون Route |
| H. ثبت و Prefix | **تست‌شده** | Prefix پیش‌فرض، از `appsettings`، از کد؛ رد ۴ مقدار نامعتبر؛ Prefix نهایی در ApiExplorer؛ قبل/بعد/دو بار نسبت به `AddApplicationService`؛ گراف کامل DI |

همچنین: Script و Bundle از میزبان فقط-NuGet تولید شد؛ Bundle بدون `appsettings.json` با `--connection` ۱۳ جدول `identity` ساخت و اجرای دوم بدون تغییر بود.

## 4. اشکال‌هایی که تست‌ها پیدا کردند و رفع شدند

| اشکال | چگونه پیدا شد | رفع |
|---|---|---|
| وابستگی چرخه‌ای `IAuthorizationService` در Handler Policy | تست Host درون‌حافظه | Resolve تنبل |
| Query ترجمه‌نشدنی (OrderBy پس از Projection) | تست یکپارچه | ترتیب پیش از Projection |
| **دو مدیر هم‌زمان یکدیگر را حذف می‌کردند و سامانه بی‌مدیر می‌شد** | تست هم‌زمانی واقعی | `sp_getapplock` |
| برنامه‌ی قالب با SQL Server بالا نمی‌آمد (`InvariantGlobalization`) | اجرای واقعی قالب | `false` فقط با Identities |
| Migration Bundle بدون `appsettings.json` شکست می‌خورد | اجرای واقعی Bundle | بررسی Connection در شروع Host |
| `--FrameworkVersion` قالب اعمال نمی‌شد (اشکال قبلی) | بازبینی قالب | `replaces` به 10.1.0 |

## 5. اجرای دوباره

```bash
cd Framework
dotnet test Poshteh.slnx -c Release

# تست یکپارچه: با Docker روشن نیازی به تنظیم نیست (Testcontainers)؛ یا یک سرور موجود:
export POSHTEH_IDENTITIES_SQL="Server=localhost,14330;User Id=sa;Password=...;TrustServerCertificate=true;Encrypt=false"
dotnet test tests/IntegrationTests/Poshteh.Identities.IntegrationTests   # POSHTEH_IDENTITIES_TEST_LOGS=1 برای لاگ

# ماتریس قالب (پکیج‌ها را در یک پوشه‌ی موقت بسازید، نه D:\NuGets):
dotnet build Poshteh.slnx -c Release -p:PoshtehPackageOutputPath=/tmp/feed
bash tools/Test-TemplateMatrix.sh /tmp/feed /tmp/matrix
```
