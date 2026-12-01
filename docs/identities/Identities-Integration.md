# یکپارچه‌سازی ماژول Identities با یک برنامه

حداقل نسخه‌ی Framework: **`10.1.0`** (همه‌ی پکیج‌های `Poshteh.*` هم‌نسخه).

ساده‌ترین راه، ساخت برنامه با قالب است: `dotnet new poshteh -n MyApp --with-identities` (با یا بدون `--ModularMonolith`). این سند افزودن دستی به یک برنامه‌ی موجود را توضیح می‌دهد.

## 1. پکیج

فقط پروژه‌ی Composition Root (پروژه‌ای که `Program.cs` دارد):

```xml
<PackageReference Include="Poshteh.Identities" />
```

پروژه‌هایی که فقط داده‌ی کاربر یا مجوز را می‌خوانند، فقط `Poshteh.Identities.Contracts` را ارجاع دهند (بدون EF Core و ASP.NET Identity).

> اگر برنامه `InvariantGlobalization=true` دارد، آن را `false` کنید: `Microsoft.Data.SqlClient` و پیام‌های فارسی به داده‌ی Culture نیاز دارند.

## 2. `Program.cs`

```csharp
builder.Services.AddAuthentication(/* Scheme واقعی شما، مثلاً JwtBearer */);
builder.Services.AddAuthorization(options =>
    options.AddPolicy("IdentityAdmin", policy => policy.RequireAuthenticatedUser()));

builder.Services.AddPoshtehIdentities(builder.Configuration);   // تنها خط ماژول

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
```

- `AddPoshtehIdentities` مستقل از ترتیب `AddApplicationService`/`AddEndpointApi` است و فراخوانی دوباره‌ی آن چیزی را تکرار نمی‌کند.
- ماژول هیچ Scheme، Cookie یا تنظیم Auth میزبان را تغییر نمی‌دهد؛ فقط دو Policy داخلی خودش را اضافه می‌کند.
- بدون `AddPoshtehIdentities`، هیچ Endpointی از پکیج نصب‌شده دیده نمی‌شود.

## 3. تنظیمات

```json
{
  "ConnectionStrings": { "Identities": "Server=...;Database=MyApp_Identities;..." },
  "Identities": {
    "RoutePrefix": "identity",
    "AdministrationPolicyName": "IdentityAdmin",
    "SelfServicePolicyName": null,
    "UserIdClaimType": "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier",
    "AdministratorRoleName": "admin",
    "DeveloperRoleName": "developer",
    "PublicRoleName": "public",
    "EnforcePermissions": true,
    "ApplyMigrationsOnStartup": false,
    "SetupKey": null,
    "AccessStampPollInterval": "00:00:05",
    "MaxPageSize": 100,
    "RequireUniqueEmail": false,
    "Password": { "RequiredLength": 12, "RequireDigit": true, "RequireLowercase": true, "RequireUppercase": true }
  }
}
```

ترتیب اولویت: پیش‌فرض ← بخش `Identities` ← کد (`AddPoshtehIdentities(configuration, options => ...)`). مقادیر نامعتبر (Prefix، `SetupKey` کوتاه‌تر از ۱۶ کاراکتر، …) در شروع برنامه خطای روشن می‌دهند؛ نبود ConnectionString اجرای Host را متوقف می‌کند ولی ابزارهای `dotnet ef` را نه.

## 3.1. راه‌اندازی اولیه (`POST {prefix}/initial`)

پس از Migration، دیتابیس خالی است. تنها Endpoint ناشناس ماژول، یک بار و فقط روی دیتابیس خالی، در یک تراکنش این‌ها را می‌سازد:

- **Accessها (منابع):** همه‌ی Endpointهای مسیردهی‌شده‌ی برنامه (Controllerها و Minimal APIها، از جمله Endpointهای خود ماژول) با Method و Route.
  - Endpoint دارای `[AllowAnonymous]`: `Public`.
  - Endpointهای ماژول: متصل به کلیدهای `IdentityPermissions` خودشان. Endpointهای `me` که کلیدی ندارند: `Authenticated`.
  - هر Controller میزبان: یک Feature هم‌نام (با Area اگر دارد) که همه‌ی Actionهایش زیر آن هستند.
  - Minimal API: `FeatureGated` بدون Feature. یعنی فقط مدیران دسترسی دارند تا وقتی که Featureی به آن وصل شود.
  - Endpoint بدون Method (Fallback) و Action با مسیردهی Conventional ثبت نمی‌شوند.
- **Featureها:** Featureهای ماژول، Featureهای هر `IIdentityPermissionCatalogContributor` و Featureهای Controllerها.
- **نقش‌ها:** نقش‌های سیستمی `admin`، `developer` و `public`.
- **اولین کاربر:** کاربری که در درخواست می‌آید (`userName`، `password`، `firstName`، `lastName`، `email`، `phoneNumber`)، به‌عنوان عضو `admin` و `developer`.

قواعد:

- درخواست باید `setupKey` برابر `Identities:SetupKey` داشته باشد. مقایسه زمان‌ثابت است.
  - اگر کلید تنظیم نشده باشد، Endpoint غیرفعال است: `Identities.Initial.Disabled.Forbidden` (403).
  - کلید اشتباه: `Identities.Initial.InvalidSetupKey.Forbidden` (403)، با یک هشدار در لاگ.
- اگر هر کاربر، نقش، Feature یا Accessی وجود داشته باشد، پاسخ `Identities.Initial.AlreadyInitialized.Conflict` (409) است و تعداد هر کدام را می‌گوید.
- دیتابیس با Migration معلق: `Identities.Initial.DatabaseNotMigrated.Conflict` (409). این Endpoint هرگز Migration اجرا نمی‌کند.
- قفل `sp_getapplock` درخواست‌های هم‌زمان را سریالی می‌کند، پس فقط یکی موفق می‌شود.
- هر خطا (مثلاً رمز ضعیف) کل تراکنش را برمی‌گرداند.
- `GET {prefix}/initial` وضعیت را برمی‌گرداند: `isInitialized` و `isSetupEnabled`.
- Access اعلام‌شده در یک Contributor بر Endpoint کشف‌شده با همان Method و Route مقدم است.
- Featureها و Accessهایی که بعد از راه‌اندازی اضافه می‌شوند (مثلاً Endpointهای نسخه‌ی بعد)، از طریق APIهای مدیریت `features` و `accesses` ثبت می‌شوند. راه‌اندازی اولیه دیگر اجرا نمی‌شود.
- کلید را در Secret یا متغیر محیطی (`Identities__SetupKey`) نگه دارید و پس از راه‌اندازی حذف کنید.

`RequireUniqueEmail`: اگر میزبان با ایمیل حساب را بازیابی می‌کند یا Login می‌گیرد، آن را `true` کنید. در این حالت ایمیل برای هر کاربر **الزامی** هم می‌شود (رفتار ASP.NET Core Identity)، پس کاربران موجود بدون ایمیل را پیش از فعال‌کردن آن اصلاح کنید.

## 4. Login در میزبان

ماژول Token صادر نمی‌کند. Login شما:

```csharp
var result = await credentials.ValidateAsync(userName, password);   // IIdentityCredentialValidator
if (!result.Succeeded) return Unauthorized();                       // LockedOut / Inactive / InvalidCredentials
await accounts.RecordSignInAsync(result.UserId!.Value);              // IIdentityAccountService
// Token خودتان را با Claim شناسه‌ی عددی کاربر (UserIdClaimType) صادر کنید.
```

`LockedOut` و `Inactive` فقط وقتی برمی‌گردند که رمز درست باشد؛ هر شکست دیگر (کاربر ناموجود، رمز اشتباه، رمز اشتباه روی حساب قفل) `InvalidCredentials` است و برای کاربر ناموجود هم هش محاسبه می‌شود. پس نمایش «حساب شما قفل است» به کاربر چیزی را لو نمی‌دهد. ولی پاسخ‌های غیر از موفق را با **یک وضعیت HTTP** برگردانید و در پیام‌ها هم تفاوتی جز این نگذارید.

برای باطل‌کردن نشست‌ها، رویداد `IdentityUserPasswordChanged` و `IdentityUserDeactivated` را با `IDomainEventHandler<T>` بگیرید (تحویل In-Process و Best-effort پس از Commit).

## 4.1. امنیت در Host

ماژول نشست و Token ندارد، پس این موارد بر عهده‌ی میزبان است:

- **بررسی Security Stamp.** تغییر رمز (`me/change-password`)، Reset مدیریتی، تغییر ایمیل (`me/change-email`) و غیرفعال‌سازی، `SecurityStamp` کاربر را عوض می‌کنند. Stamp را هنگام Login در Token یا Cookie بگذارید و دوره‌ای (یا در هر درخواست حساس) با مقدار فعلی مقایسه کنید؛ در غیر این صورت Token قبلی تا انقضا معتبر می‌ماند. رویدادهای بالا Best-effort هستند و جایگزین این بررسی نیستند.
- **تأخیر لغو دسترسی.** تغییر نقش، Feature یا وضعیت کاربر روی همان Instance بلافاصله اعمال می‌شود، ولی Instanceهای دیگر تا `AccessStampPollInterval` (پیش‌فرض ۵ ثانیه) از Cache قبلی استفاده می‌کنند. اگر این پنجره برای شما زیاد است، آن را کم کنید (هزینه: یک Query سبک در هر بازه برای هر Instance).
- **Rate Limiting روی Login.** Lockout ماژول فقط حدس زدن رمز یک حساب را محدود می‌کند، نه امتحان کردن یک رمز روی حساب‌های زیاد (Password Spraying) یا قفل کردن عمدی حساب دیگران. روی Endpoint Login خودتان محدودیت بر اساس IP و نام کاربری بگذارید، مثلاً با `AddRateLimiter` و `RequireRateLimiting`.
- **زمان پاسخ Login.** ماژول برای کاربر ناموجود هم هش را بررسی می‌کند، ولی شمارش تلاش ناموفق برای حساب موجود یک نوشتن در پایگاه داده اضافه دارد (چند میلی‌ثانیه). اگر میزبان به یکسانی دقیق‌تری نیاز دارد، به پاسخ‌های ناموفق تأخیر ثابت یا تصادفی اضافه کند.
- **`ProfilePictureUrl`.** ماژول فقط نشانی مطلق `https` را می‌پذیرد، ولی Frontend همچنان آن را فقط در `src` تصویر به کار ببرد (نه `href` یا HTML خام) و در صورت نیاز با CSP دامنه‌های مجاز تصویر را محدود کند.
- **بازیابی حساب با ایمیل.** اگر دارید، `RequireUniqueEmail` را روشن کنید (بخش 3) و قبل از فرستادن لینک بازیابی، `EmailConfirmed` را بررسی کنید: تغییر ایمیل از `me/change-email` آن را `false` می‌کند.

## 5. مجوزهای برنامه‌ی خودتان

```csharp
public sealed class ShopCatalog : IIdentityPermissionCatalogContributor
{
    public string Source => "Shop";
    public void Contribute(IIdentityPermissionCatalogBuilder builder) => builder
        .AddFeature("Shop.Orders.View", "View orders")
        .AddAccess("Shop.Orders.List", "List orders", "GET", "api/orders", IdentityAccessMode.FeatureGated, "Shop.Orders.View");
}
builder.Services.AddSingleton<IIdentityPermissionCatalogContributor, ShopCatalog>();
```

راه‌اندازی اولیه (بخش 3.1) آن‌ها را همراه با Endpointهای کشف‌شده در دیتابیس خالی می‌نویسد. تغییرات بعدی از طریق APIهای مدیریت انجام می‌شوند. در Authorization خودتان از `IIdentityPermissionService.HasPermissionAsync` یا `CheckEndpointAccessAsync` استفاده کنید.

## 6. Extension Pointها

با ثبت پیش از `AddPoshtehIdentities` جایگزین می‌شوند: `IIdentityAuditSink` (پیش‌فرض: ILogger)، `IIdentityPasswordRule` (چندتایی)، و پیاده‌سازی‌های `IIdentityUserReader`/`IIdentityPermissionService`/`IIdentityAccountService`/`IIdentityCredentialValidator`.

## 7. قالب پاسخ و بومی‌سازی

- پاسخ‌ها `ApiResponse` هستند (`success`, `message`, `code`, `errors`, `data`). اگر بقیه‌ی برنامه ProblemDetails دارد، فرانت دو شکل پاسخ می‌بیند.
- پیام‌ها فارسی و انگلیسی (resx با پیشوند `Identities.`). با `AddPoshtehJsonLocalization` هر کلید را می‌توانید در JSON خودتان بازنویسی کنید؛ بقیه از resx خوانده می‌شوند.

## 8. محدودیت‌ها

- تک‌مستأجر، کاربران سراسری؛ فقط SQL Server.
- `IdentityOptions` ASP.NET Core سراسری است؛ اگر میزبان خودش Identity دیگری دارد، سیاست رمز مشترک می‌شود.
- دسترسی مستقیم به `IdentitiesDbContext` بخشی از API نیست (و `internal` است)؛ داده‌ی حساس دارد.
- رویدادها Outbox ندارند: توقف Process بین Commit و انتشار، رویداد را از دست می‌دهد.
