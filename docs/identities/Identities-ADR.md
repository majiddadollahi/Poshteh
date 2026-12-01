# تصمیم‌های معماری ماژول Poshteh Identities (Gate 2)

تاریخ: ۲۰۲۶-۱۱-۱۲. وضعیت: **تأییدشده توسط مالک محصول در ۲۰۲۶-۱۱-۱۲** (پاسخ پرسش‌های باز در انتهای سند).

ورودی‌ها: تحلیل Gate 1 (تأییدشده با تصمیم‌های T1 تا T12) و پرامپت اولیه‌ی ماژول. هر جا این سند با پرامپت فرق دارد، دلیلش یک تصمیم مالک است و همان‌جا ذکر شده.

## فهرست

| ADR | موضوع |
|---|---|
| 01 | پکیج‌ها، ساختار و نسخه |
| 02 | تغییرات افزایشی هسته |
| 03 | Persistence، Migration و تراکنش |
| 04 | مدل داده |
| 05 | مرز با Authentication و Authorization میزبان |
| 06 | مدل دسترسی، Escalation و آخرین مدیر |
| 07 | سطح عمومی Contracts |
| 08 | API، قالب پاسخ و Prefix |
| 09 | ثبت در DI |
| 10 | Cache چند Instance |
| 11 | رویدادها و Audit |
| 12 | Seed، کاتالوگ و اولین مدیر |
| 13 | Template |
| 14 | تست و انتشار |

---

## ADR-01. پکیج‌ها، ساختار و نسخه

**تصمیم.**

| پکیج | محتوا | وابستگی مجاز |
|---|---|---|
| `Poshteh.Identities.Contracts` | Interfaceها، DTOها، Enumها، رویدادهای عمومی، کلیدهای دسترسی ماژول | فقط `Poshteh.Core.Contract` و `Poshteh.Core.Domain` |
| `Poshteh.Identities` | Domain، Application، Infrastructure، Api، Registration، Localization و Migrationها | Contracts، `Poshteh.Core.ApplicationService`، `Poshteh.Endpoint.Api`، EF Core SqlServer، Shared Framework `Microsoft.AspNetCore.App` (برای ASP.NET Identity) |

```text
Framework/src/06.Modules/
  Poshteh.Identities.Contracts/  Users/ Roles/ Features/ Accesses/ Permissions/ Credentials/ Events/ Extensibility/
  Poshteh.Identities/            Domain/ Application/ Infrastructure/ Api/ Registration/ Localization/
```

- همه‌ی کلاس‌های `Poshteh.Identities` به‌جز سطح Registration، Options و `IdentitiesDbContext` (ADR-03) `internal` هستند.
- نسخه **`10.1.0`** برای همه‌ی پکیج‌های پشته (T12)، با همان `PoshtehVersion`.
- حداقل نسخه‌ی Framework که Identities روی آن کار می‌کند: `10.1.0`، چون به تغییرات ADR-02 نیاز دارد.

**پیامد.** با افزودن دو پروژه به `Poshteh.slnx`، **Tag بعدی (`v10.1.0`) این دو پکیج را هم روی nuget.org منتشر می‌کند.** افزودن به Solution در ابتدای Gate 3 انجام می‌شود، ولی هیچ Tag یا اجرای Workflow بدون دستور صریح شما انجام نمی‌شود.

---

## ADR-02. تغییرات افزایشی هسته

همه‌ی این تغییرات افزایشی‌اند و با Package Validation در مقایسه با `10.0.3` کنترل می‌شوند (بدون CP خطا).

| # | فایل | تغییر | دلیل |
|---|---|---|---|
| C1 | `ApplicationService/DependencyInjection/ServiceCollectionExtensions.cs` | `AddApplicationService` زیرساخت را با `TryAdd` و Behaviorها را با `TryAddEnumerable` ثبت می‌کند. متد عمومی تازه‌ی `AddPoshtehApplicationCore()` فقط زیرساخت را ثبت می‌کند و `AddPoshtehHandlersFrom(Assembly)` فقط Handlerها و `IValidator<T>`های یک Assembly را Scan می‌کند (با Marker برای جلوگیری از Scan تکراری) | M1 |
| C2 | همان فایل | `AddPoshtehLocalization(configure)` به‌جای Instance ثابت، `configure`ها را انباشته اجرا می‌کند | M2 |
| C3 | `Localization/Json/JsonMessageLocalizer.cs` | اگر کلید در Catalog نبود، پیش از Fallback به providerهای resx ثبت‌شده با `AddPoshtehMessageResources` رجوع می‌کند | M6، T11 |
| C4 | `Behaviors/TransactionBehavior.cs` و Marker تازه‌ی `IBypassUnitOfWork` | Commandی که این Marker را دارد، `IUnitOfWork` میزبان را Commit نمی‌کند | T7 |
| C5 | `Endpoint.Api/Controllers/BaseApiController.cs` | اگر `IJsonMessageLocalizer` ثبت نشده باشد، یک Adapter روی `IMessageLocalizer` (resx) با همان رفتار `Get` استفاده می‌شود | پیامد T10 (بخش ADR-08) |

**تفاوت رفتاری قابل اعلام (Release Note).** پس از C1، ثبت سفارشی `ICommandDispatcher`/`IQueryDispatcher`/`IClock` **پیش از** `AddApplicationService` حفظ می‌شود و دیگر بازنویسی نمی‌شود. فراخوانی دوباره‌ی `AddApplicationService` دیگر Behaviorها را تکراری نمی‌کند.

**M3 (نگاشت 403 در `ToApiResult`) انجام نمی‌شود.** با T10 ماژول از `BaseApiController` استفاده می‌کند که 403 و 409 را از قبل دارد. هسته کمینه می‌ماند.

---

## ADR-03. Persistence، Migration و تراکنش

**تصمیم.**

1. `IdentitiesDbContext : IdentityDbContext<IdentityUserEntity, IdentityRoleEntity, long, …>`، **`public sealed`**. دلیل: ابزار `dotnet ef` در پروژه‌ی میزبان باید آن را با `--context` پیدا کند. استفاده‌ی مستقیم از آن جزو API پایدار نیست و در مستندات با هشدار داده‌های حساس می‌آید (بند 8.7 پرامپت).
2. Provider فقط SQL Server. Schema ثابت `identity`. جدول تاریخچه `identity.__EFMigrationsHistory`. `MigrationsAssembly("Poshteh.Identities")` صریح.
3. Connection از این ترتیب: `options.ConfigureDbContext` در کد، سپس `ConnectionStrings:Identities`. نبود هر دو خطای روشن در Startup (`ValidateOnStart`).
4. `AddSqlCommandPersistence` برای این Context فراخوانی نمی‌شود و `IUnitOfWork` و `BaseCommandDbContext` میزبان دست نمی‌خورند.
5. همه‌ی Commandهای ماژول `IBypassUnitOfWork` دارند (C4). Handlerهای دارای چند عملیات (مثل حذف کاربر با Guard آخرین مدیر) تراکنش صریح را داخل `Database.CreateExecutionStrategy()` می‌گیرند تا با `EnableRetryOnFailure` سازگار باشند.
6. هیچ Foreign Key از ماژول‌های دیگر الزامی نیست. ارجاع به کاربر فقط با `long UserId`.
7. **Migration هرگز در Production خودکار اجرا نمی‌شود.** Option `ApplyMigrationsOnStartup` (پیش‌فرض `false`) فقط برای توسعه. Template آن را فقط در `appsettings.Development.json` روشن می‌کند. `EnsureCreated` هیچ‌جا استفاده نمی‌شود.
8. تولید Script و Bundle از پروژه‌ای که فقط NuGet دارد در Gate 3 تست می‌شود. نیاز میزبان به `Microsoft.EntityFrameworkCore.Design` مستند می‌شود.
9. اگر میزبان دیتابیس Identities را با دیتابیس خودش یکی کند و از `EnsureCreated` استفاده کند، `EnsureCreated` به‌خاطر وجود جدول‌ها کاری نمی‌کند. این حالت تست و مستند می‌شود؛ توصیه: Connection جدا.

**جایگزین ردشده.** ارث‌بری از `BaseCommandDbContext`: با `IdentityDbContext` قابل ترکیب نیست و `UserManager` خودش `SaveChanges` می‌کند.

---

## ADR-04. مدل داده

`InitialCreate` تمیز، بدون انتقال داده‌ی مرجع.

| جدول (`identity.`) | ستون‌های غیر استاندارد ASP.NET Identity | تفاوت با مرجع |
|---|---|---|
| `Users` | `FirstName`، `LastName`، `IsActive`، `RegisteredAt`، `LastSignInAt`، `ProfilePictureUrl`، `ConcurrencyStamp` استاندارد | حذف `AccountType`، همه‌ی فیلدهای Vendor و `NationalId` (خاص ایران؛ میزبان در جدول خودش با `UserId`) |
| `Roles` | `Description`، `IsSystemRole`، `IsActive` | بدون تغییر |
| `UserRoles`، `UserClaims`، `RoleClaims`، `UserLogins`، `UserTokens` | — | جدول‌های استاندارد؛ بدون Endpoint |
| `Features` | `Key` (یکتا)، `Title`، `IsEnabled`، `ParentId`، `IsDependent`، `SortOrder` | `PersianTitle` به `Title`؛ `NumericCode` حذف |
| `Accesses` | `Key` (یکتا)، `Title`، `Source`، `HttpMethod`، `RoutePattern`، `Mode`، `IsEnabled`، `IsOrphaned`، `CreatedAt`، `UpdatedAt` | `Application` به `Source`؛ `Panel` و `Requirements` حذف؛ `IsOrphaned` برای غیرفعال‌سازی نرم Sync |
| `RoleFeatures`، `FeatureAccesses` | کلید ترکیبی | بدون تغییر |
| `AccessStamps` | یک ردیف، `Version bigint` | تازه (ADR-10) |

`AccessMode`: `FeatureGated`، `Authenticated`، `Public` (بازطراحی بخش 4 تحلیل).

حذف Feature دارای فرزند خطای `Identities.Feature.HasChildren.Conflict` (409) می‌دهد، نه استثنا.

---

## ADR-05. مرز با Authentication و Authorization میزبان

**ماژول ندارد:** Login، Logout، Token، Refresh Token، Session، Authentication Scheme، Cookie، `AddIdentity` و وابستگی JWT. هیچ تنظیم Auth میزبان را تغییر نمی‌دهد. فقط `AddIdentityCore<TUser>().AddRoles<TRole>().AddEntityFrameworkStores<IdentitiesDbContext>()`.

**ارتباط با میزبان:**

| مسیر | سازوکار |
|---|---|
| Login میزبان (T1) | `IIdentityCredentialValidator` در Contracts: نام کاربری و رمز را با `UserManager` و Lockout بررسی می‌کند و فقط نتیجه (`UserId`، موفق، قفل، غیرفعال) را برمی‌گرداند. Token صادر نمی‌کند. برای کاربر ناموجود یک هش ساختگی بررسی می‌شود و «قفل» و «غیرفعال» فقط با رمز درست گزارش می‌شوند تا وجود حساب لو نرود |
| خواندن داده | `IIdentityUserReader` و `IIdentityPermissionService` (ADR-07) |
| حفاظت APIهای مدیریتی | `options.AdministrationPolicyName`: همه‌ی Controllerهای مدیریتی به آن نیاز دارند |
| حفاظت APIهای `me` (T2) | `options.SelfServicePolicyName`؛ پیش‌فرض همان `AdministrationPolicyName` |
| شناسه‌ی کاربر جاری | از `HttpContext.User` با `options.UserIdClaimType` (پیش‌فرض `ClaimTypes.NameIdentifier`) |

**Fail-Closed.**

- اگر `AdministrationPolicyName` تنظیم نشده باشد، ماژول Policy داخلی `Poshteh.Identities.NotConfigured` را به کار می‌برد که همیشه رد می‌کند، و در Startup یک هشدار سطح `Warning` ثبت می‌شود. نصب ماژول هرگز APIها را عمومی نمی‌کند.
- اگر میزبان هیچ Authentication Scheme نداشته باشد، Startup هشدار می‌دهد. پاسخ درست 401 به Scheme مسدودکننده‌ی Template بستگی دارد (T4، ADR-13).
- هیچ Action با `AllowAnonymous` یا بدون Policy وجود ندارد؛ یک تست Reflection این را کنترل می‌کند.

**Password Policy (T6).** پیش‌فرض: حداقل ۱۲ کاراکتر با حرف کوچک، حرف بزرگ و عدد؛ قابل تنظیم با `options.Password`. Lockout با پیش‌فرض‌های ASP.NET Identity.

**Self-service.** `PUT me` ایمیل ندارد؛ تغییر ایمیل فقط با `POST me/change-email` و رمز فعلی است (ایمیل تأییدنشده می‌شود و Security Stamp عوض می‌شود). `RequireUniqueEmail` با `options.RequireUniqueEmail` تنظیم می‌شود (پیش‌فرض `false`). `ProfilePictureUrl` فقط نشانی مطلق `https` است.

---

## ADR-06. مدل دسترسی، Escalation و آخرین مدیر

**ارزیابی (T3).** با `EnforcePermissions = true` (پیش‌فرض)، هر Action علاوه بر Policy میزبان یک کلید دسترسی ماژول هم لازم دارد:

1. کاربر غیرفعال: هیچ دسترسی (نقص بحرانی مرجع رفع می‌شود).
2. عضو نقش مدیر کامل (`options.AdministratorRoleName`، پیش‌فرض `admin`) یا نقش توسعه‌دهنده (`options.DeveloperRoleName`، پیش‌فرض `developer`) **و نقش فعال**: همه‌ی دسترسی‌ها (ADR-12).
3. در غیر این صورت: اجتماع کلیدهای Feature فعال در نقش‌های **فعال** کاربر.

**کلیدهای دسترسی ماژول** (در Contracts به‌صورت ثابت):

| کلید | Actionها |
|---|---|
| `Identities.Users.View` | فهرست، جستجو، جزئیات و نقش‌های کاربر |
| `Identities.Users.Create` / `Update` / `Delete` | ایجاد، ویرایش، حذف |
| `Identities.Users.Activate` / `Deactivate` | فعال و غیرفعال‌سازی |
| `Identities.Users.ResetPassword` | Reset مدیریتی رمز |
| `Identities.Users.ManageRoles` | تخصیص نقش به کاربر |
| `Identities.Roles.View` / `Create` / `Update` / `Delete` / `Activate` / `Deactivate` | نقش‌ها |
| `Identities.Roles.ManageFeatures` | تخصیص Feature به نقش |
| `Identities.Permissions.View` / `Create` / `Update` / `Delete` | Feature و Access |

نگاشت کامل از کلیدهای مرجع در `Identities-Implementation.md` می‌آید.

**قوانین Escalation** (در Handler، نه Controller):

- فقط مدیر کامل می‌تواند نقش مدیر کامل را بدهد یا بگیرد، یا نقش `IsSystemRole` را ویرایش کند.
- هر کس فقط نقشی را می‌تواند به کاربر بدهد که **همه‌ی** Featureهای آن نقش را خودش داشته باشد.
- هر کس فقط Featureی را می‌تواند به نقش بدهد که خودش دارد.
- کسی نمی‌تواند نقش‌های خودش را تغییر دهد.
- هیچ‌کس (حتی مدیر کامل) نمی‌تواند رمز خودش را با `reset-password` بازنشانی کند، چون این مسیر رمز فعلی را دور می‌زند؛ کاربر باید از `me/change-password` استفاده کند (`Identities.Permission.SelfPasswordReset.Forbidden`).
- کاربر غیرمدیر نمی‌تواند کاربر دارای نقش مدیر/سیستمی یا Featureهایی بیشتر از خودش را ویرایش، حذف، فعال/غیرفعال یا Reset Password کند.
- تعریف‌های Access و Feature بخشی از مرز Authorization هستند؛ ایجاد، ویرایش، حذف و تغییر اتصال آن‌ها فقط برای مدیر کامل مجاز است. `Permissions.View` برای مشاهده قابل واگذاری می‌ماند، اما واگذاری سایر `Permissions.*` حق بازنویسی این مرز را ایجاد نمی‌کند.

خطاهای Escalation با کدهای پایدار `Identities.Permission.*.Forbidden` و وضعیت HTTP 403 برمی‌گردند.

**آخرین مدیر.** حذف، غیرفعال‌سازی یا برداشتن نقش مدیر از آخرین مدیر فعال، و غیرفعال‌سازی خود نقش مدیر، با خطای `Identities.User.LastAdministrator.Conflict` (409) رد می‌شود. بررسی داخل همان تراکنش با قفل `UPDLOCK, HOLDLOCK` روی ردیف‌های عضویت مدیر انجام می‌شود تا دو درخواست هم‌زمان هر دو موفق نشوند.

---

## ADR-07. سطح عمومی Contracts

همه در `Poshteh.Identities.Contracts`. هیچ DTOی `PasswordHash`، `SecurityStamp` یا Token ندارد.

| Interface | متدها | مصرف‌کننده |
|---|---|---|
| `IIdentityUserReader` | `GetByIdAsync`، `GetByIdsAsync`، `FindByUserNameAsync`، `IsActiveAsync`، `GetUserIdsInRoleAsync` | ماژول‌های دیگر، اعلان‌ها |
| `IIdentityAccountService` | `CreateAccountAsync(CreateIdentityAccountRequest)` → `Result<long>`، `RecordSignInAsync(userId)` | ثبت‌نام و Login میزبان |
| `IIdentityCredentialValidator` | `ValidateAsync(userName, password)` → `IdentityCredentialResult` | Login میزبان (T1) |
| `IIdentityPermissionService` | `IsAdministratorAsync`، `HasPermissionAsync`، `HasAnyPermissionAsync`، `GetPermissionsAsync`، `GetAccessVersionAsync` | Authorization میزبان |
| `IIdentityPermissionCatalogContributor` | `Contribute(IIdentityPermissionCatalogBuilder)` | میزبان برای تعریف Feature و Access خودش (Extension Point، ADR-12) |
| `IIdentityAuditSink` | `RecordAsync(IdentityAuditEntry)` | Extension Point؛ پیش‌فرض ثبت در `ILogger` |
| `IIdentityPasswordRule` | `Validate(password, userName)` → کدهای خطا | Extension Point برای قوانین اضافه‌ی رمز |

رویدادهای عمومی (`DomainEvent`): `IdentityUserCreated`، `IdentityUserActivated`، `IdentityUserDeactivated`، `IdentityUserDeleted`، `IdentityUserRolesChanged`، `IdentityRoleFeaturesChanged`، `IdentityUserPasswordChanged` (برای باطل کردن نشست‌ها در Auth میزبان).

Commandها و Queryها در Contracts نمی‌آیند، چون `ICommand` در `ApplicationService` است (بند 7.1 پرامپت). نیاز واقعی به عمومی شدن آن‌ها دیده نشد.

---

## ADR-08. API، قالب پاسخ و Prefix

**قالب پاسخ (T10).** Controllerها از `BaseApiController` پشته ارث می‌برند و پاسخ‌ها `ApiResponse`/`ApiResponse<T>` هستند. این تصمیم بند 10.1 پرامپت را لغو می‌کند.

پیامدهای T10:

| پیامد | راه‌حل |
|---|---|
| `BaseApiController` فقط با `IJsonMessageLocalizer` (JSON Localization) کار می‌کند؛ میزبان resx خطا می‌گیرد | C5: Adapter روی `IMessageLocalizer` |
| `IActionResult` برای Swagger Schema ندارد | `[ProducesResponseType<ApiResponse<T>>]` روی همه‌ی Actionها؛ تست Schema در سناریو B |
| خطای اعتبارسنجی | Validatorها `ValidationException` می‌دهند. `LocalizationValidationExceptionFilter` با یک Convention **فقط روی Controllerهای ماژول** اعمال می‌شود تا میزبان تغییر نکند |
| وضعیت HTTP | از `ApiErrorStatusCodes` پشته. کدهای خطای ماژول با پسوندهای `NotFound`، `Conflict`/`AlreadyExists`، `Forbidden` نام‌گذاری می‌شوند |
| پاسخ کاربر برنامه‌ای که ProblemDetails دارد | فرانت دو شکل پاسخ می‌بیند؛ مستند می‌شود |

**Prefix.**

- ترتیب: `options.RoutePrefix` در کد، سپس `Identities:RoutePrefix`، سپس `identity`.
- Controllerها فقط Route نسبی دارند (مثل `users`). یک `IApplicationModelConvention` فقط روی Controllerهای Assembly ماژول Prefix را اضافه می‌کند. Swagger مسیر نهایی را می‌بیند.
- مقدار خالی، دارای `//`، `..`، یا نویسه‌ی غیرمجاز در Startup خطا می‌دهد.
- برخورد Route با میزبان: یک تست که دو Endpoint هم‌مسیر را بررسی می‌کند و رفتار `AmbiguousMatchException` مستند می‌شود.

**«نصب‌شده ولی ثبت‌نشده» (M4).** Controllerها `internal` هستند تا `ControllerFeatureProvider` پیش‌فرض آن‌ها را کشف نکند. `AddPoshtehIdentities` یک `ControllerFeatureProvider` اختصاصی ثبت می‌کند. **این در ابتدای Gate 3 با یک Spike تأیید می‌شود.** اگر Spike شکست خورد، گزینه‌ی دوم حذف Assembly از `ApplicationPartManager` در غیاب Marker است و در گزارش ثبت می‌شود.

**سقف صفحه:** ۱۰۰. متد `MapPoshtehIdentities` وجود ندارد؛ `MapControllers` میزبان کافی است.

---

## ADR-09. ثبت در DI

```csharp
builder.Services.AddPoshtehIdentities(builder.Configuration);
builder.Services.AddPoshtehIdentities(builder.Configuration, options =>
{
    options.RoutePrefix = "admin/identity";
    options.AdministrationPolicyName = "IdentityAdmin";
});
```

داخل این متد، به ترتیب:

1. Marker: فراخوانی دوباره بی‌اثر است.
2. `AddPoshtehApplicationCore()` و `AddPoshtehHandlersFrom(typeof(IdentitiesModule).Assembly)` (C1). هیچ Scan دیگری انجام نمی‌شود.
3. Options با `BindConfiguration("Identities")`، `IValidateOptions` و `ValidateOnStart`. هیچ `BuildServiceProvider` داخل متد نیست.
4. `internal` متدهای `AddIdentitiesPersistence`، `AddIdentitiesApplication`، `AddIdentitiesApi`.
5. `AddPoshtehMessageResources<IdentitiesMessages>("Identities.")`.
6. Extension Pointها (`IIdentityAuditSink`، `IIdentityPasswordRule`، رابط‌های Contracts) با `TryAdd` تا میزبان بتواند جایگزین کند.
7. Lifetime: Scoped؛ Singleton فقط برای Cache (ADR-10) و Optionها.

مستقل از ترتیب نسبت به `AddApplicationService` و `AddEndpointApi` میزبان؛ تعداد هر Behavior و Handler و کل گراف با `ValidateOnBuild` و `ValidateScopes` تست می‌شود.

خارج از این متد فقط `UseAuthentication`، `UseAuthorization` و `MapControllers` هستند که Template تولید می‌کند.

---

## ADR-10. Cache چند Instance (T8)

- Cache دسترسی کاربر و Registry دسترسی‌ها Singleton و درون‌حافظه‌ای هستند.
- هر تغییری که روی دسترسی اثر دارد (نقش، Feature، Access، عضویت، فعال یا غیرفعال‌سازی) داخل **همان تراکنش** `identity.AccessStamps.Version` را یکی بالا می‌برد.
- هر Instance حداکثر هر `options.AccessStampPollInterval` (پیش‌فرض ۵ ثانیه) نسخه را می‌خواند و اگر عوض شده بود Cache را خالی می‌کند. حداکثر تأخیر ابطال در Instanceهای دیگر برابر همین فاصله است و مستند می‌شود. در Instance خودی، ابطال بلافاصله است.
- نوشتن در Cache با Generation چک می‌شود تا داده‌ی کهنه پس از ابطال ننشیند (نقص مرجع).
- `GetAccessVersionAsync` همین نسخه را برمی‌گرداند و بین Instanceها پایدار است.

---

## ADR-11. رویدادها و Audit (T9)

- `IdentitiesDbContext` جدول Outbox ندارد. رویدادهای ADR-07 **پس از Commit موفق تراکنش ماژول** با `IDomainEventDispatcher` پشته In-Process منتشر می‌شوند. Best-effort: خطای Handler تراکنش را برنمی‌گرداند و ثبت می‌شود.
- **محدودیت اعلام‌شده:** اگر Process بین Commit و انتشار متوقف شود، رویداد از دست می‌رود. Outbox اختصاصی کار آینده است.
- Audit عملیات حساس (ایجاد، حذف، فعال یا غیرفعال‌سازی، Reset رمز، تغییر نقش و Feature) از طریق `IIdentityAuditSink` با شناسه‌ی کاربر انجام‌دهنده، هدف، عملیات و زمان (`IClock`). Audit همگام و پس از Commit است.

---

## ADR-12. Seed، کاتالوگ و اولین مدیر

> **بازنگری (۲۰۲۶-۱۱-۲۰، تصمیم مالک محصول):** همگام‌سازی Idempotent هنگام شروع (`IIdentitiesInitializer`، `InitializeOnStartup`) و `BootstrapAdministrator` حذف شدند و این مسیر جایگزین آن‌ها شد. جزئیات: [Identities-Integration.md](Identities-Integration.md)، بخش 3.1.

- **راه‌اندازی یک‌باره:** `POST {prefix}/initial` تنها Endpoint ناشناس ماژول است (`InitialController`). فقط روی دیتابیس Migrate‌شده و **کاملاً خالی** کار می‌کند: هیچ کاربر، نقش، Feature یا Accessی نباید وجود داشته باشد؛ وگرنه 409 با تعداد موجود. همه‌چیز در یک تراکنش و با قفل `sp_getapplock` نوشته می‌شود.
- **محافظت:** `options.SetupKey` (حداقل ۱۶ کاراکتر، از Secret یا متغیر محیطی). بدون آن Endpoint غیرفعال است (403) و با کلید اشتباه هم 403 می‌دهد. Template یک کلید تصادفی مخصوص همان برنامه فقط در `appsettings.Development.json` می‌گذارد.
- **کاتالوگ:** Featureها و Accessهای خود ماژول، هر `IIdentityPermissionCatalogContributor` میزبان، و **همه‌ی Endpointهای مسیردهی‌شده** که خودکار کشف می‌شوند (`EndpointCatalogSource`):
  - Endpoint ناشناس: `Public`.
  - Endpointهای ماژول: متصل به کلیدهای `IdentityPermissions` خودشان.
  - هر Controller میزبان: یک Feature که همه‌ی Actionهایش زیر آن هستند.
  - Minimal API: `FeatureGated` بدون Feature.
  - Access اعلام‌شده در Contributor بر Endpoint کشف‌شده مقدم است.
- **بعد از راه‌اندازی:** Featureها و Accessهای بعدی از طریق APIهای مدیریت ثبت می‌شوند و راه‌اندازی اولیه دوباره اجرا نمی‌شود.
- **نقش‌های پیش‌فرض:** راه‌اندازی اولیه سه نقش سیستمی (غیرقابل حذف و تغییر نام) را می‌سازد:
  - `admin` (`options.AdministratorRoleName`): مدیر کامل؛ همه‌ی دسترسی‌ها بدون لینک Feature (ADR-06).
  - `developer` (`options.DeveloperRoleName`): بالاتر از `admin`؛ عضو فعال آن مثل مدیر کامل همه‌ی دسترسی‌ها را دارد (بدون لینک Feature). فقط توسعه‌دهنده می‌تواند این نقش را ویرایش کند، به آن عضو اضافه یا کم کند، یا کاربری را که این نقش را دارد مدیریت کند؛ حتی `admin` هم نه (`Identities.Permission.DeveloperRole.Forbidden`). این قاعده مستقل از `EnforcePermissions` همیشه اعمال می‌شود. آخرین توسعه‌دهنده‌ی فعال قابل حذف یا غیرفعال‌سازی نیست و خود نقش غیرفعال نمی‌شود (`Identities.User.LastDeveloper.Conflict`). کاربر ساخته‌شده در راه‌اندازی اولیه عضو هر دو نقش `admin` و `developer` می‌شود و تنها راه ساخت اولین توسعه‌دهنده همین است.
  - `public` (`options.PublicRoleName`): بدون Feature؛ مدیر Feature به آن می‌دهد. به‌صورت خودکار به کاربران جدید داده نمی‌شود. برخلاف سایر نقش‌های سیستمی، عضویت در آن کاربر را «فقط‌مدیر» نمی‌کند و تخصیص آن تابع قاعده‌ی زیرمجموعه‌ی Featureهاست.
  - سه نام باید متمایز باشند (بدون حساسیت به حروف)، وگرنه Startup خطا می‌دهد.
- **اولین مدیر:** نام کاربری، رمز و مشخصات در بدنه‌ی درخواست راه‌اندازی اولیه می‌آیند، نه در Configuration. رمز با همان قواعد `Identities:Password` بررسی می‌شود و شکست آن کل تراکنش را برمی‌گرداند.

---

## ADR-13. Template

- Symbol bool `WithIdentities` با پیش‌فرض `false`؛ نام خط فرمان `--with-identities` در `.template.config/dotnetcli.host.json`.
- شرط‌ها روی `Directory.Packages.props`، `.csproj` پروژه‌ی Composition Root، `appsettings.json`، `appsettings.Development.json` و **هر دو** `Program.cs`.
- فقط `Poshteh.Identities` به Composition Root اضافه می‌شود؛ Contracts به هیچ پروژه‌ای اضافه نمی‌شود چون نمونه‌ی Ordering مصرفش نمی‌کند.
- نسخه از `$(PoshtehFrameworkVersion)`، بدون Floating. پیش‌فرض `FrameworkVersion` در `template.json` برابر `10.1.0`، هم‌خوان با چک نسخه‌ی CI.
- **Scheme مسدودکننده (T4):** یک کلاس کوچک داخل پروژه‌ی تولیدشده (`NoAuthenticationHandler`) که همیشه `NoResult` می‌دهد و Challenge آن 401 است، با توضیح «این را با Auth واقعی خود جایگزین کنید». ماژول آن را ثبت نمی‌کند.
- `Program.cs` تولیدشده: یک خط `AddPoshtehIdentities`، Policy نمونه‌ی `IdentityAdmin` (`RequireAuthenticatedUser`)، و `UseAuthentication()`/`UseAuthorization()` پیش از `MapControllers()`.
- `appsettings.json`: `ConnectionStrings:Identities` (SQL Server؛ برنامه‌ی نمونه روی SQLite می‌ماند) و بخش `Identities` با `RoutePrefix: "identity"` و `AdministrationPolicyName: "IdentityAdmin"`.
- سورس ماژول کپی نمی‌شود. بدون پارامتر، خروجی با Template فعلی معادل است (سناریو A).

---

## ADR-14. تست و انتشار

| لایه | پروژه | اجرا |
|---|---|---|
| واحد | `tests/UnitTests/Poshteh.Identities.Tests` | همیشه |
| معماری | `tests/ArchitectureTests/Poshteh.Identities.ArchitectureTests` (Reflection، بدون کتابخانه‌ی جدید) | همیشه |
| قرارداد | `tests/ContractTests/Poshteh.Identities.ContractTests`: گراف Contracts بدون EF و ASP.NET Identity | همیشه |
| یکپارچه | `tests/IntegrationTests/Poshteh.Identities.IntegrationTests` با `WebApplicationFactory` و SQL Server واقعی | فقط با متغیر محیطی `POSHTEH_IDENTITIES_SQL`؛ در غیاب آن `Skip` شفاف |
| ماتریس Template و سناریوهای A تا H | اسکریپت در `Framework/tools/` | دستی و محلی، با Feed محلی و `--PoshtehFeed` |

- همه‌ی Buildهای Gate 3 و 4 با `PoshtehPackageOutputPath` به مسیر موقت انجام می‌شوند تا `D:\NuGets` آلوده نشود.
- Package Validation در مقایسه با `10.0.3` برای همه‌ی پکیج‌های موجود، در پایان Gate 3.
- **انتشار فقط با دستور صریح شما.** Gate 4 با گزارش نهایی و فرمان‌های پیشنهادی Tag تمام می‌شود.

---

## پرسش‌های باز برای تأیید Gate 2

1. نام پیش‌فرض نقش مدیر کامل: `Administrator` (پیشنهاد این سند) یا `admin` مثل مرجع؟
2. حذف `NationalId` از `Users` (ADR-04)؛ در صورت نیاز، میزبان آن را در جدول خودش نگه می‌دارد.
3. بقیه‌ی ADRها همان‌طور که نوشته شده‌اند.

### پاسخ مالک محصول (۲۰۲۶-۱۱-۱۲)

1. نام پیش‌فرض نقش مدیر کامل: **`admin`** (مطابق مرجع). `options.AdministratorRoleName` همچنان قابل تغییر است. این پاسخ بند ADR-06 را به‌روز می‌کند.
2. حذف `NationalId`: تأیید شد.
3. بقیه‌ی ADRها: تأیید شد.

## مغایرت‌های پیاده‌سازی با این سند (Gate 3 و 4)

هر مورد با دلیل و شاهد اجرا ثبت شده است.

| ADR | سند می‌گفت | پیاده‌سازی | دلیل و شاهد |
|---|---|---|---|
| 03.1 | `IdentitiesDbContext` عمومی (`public`) | **`internal`** | ابزار `dotnet ef` در پروژه‌ی میزبانی که فقط NuGet دارد، Context داخلی را از DI پیدا می‌کند؛ Script و Bundle واقعاً تولید و روی SQL Server اجرا شدند (Identities-Testing.md). با `internal` ماندن، Entityهای حاوی `PasswordHash` هم وارد API عمومی نمی‌شوند. |
| 03.3 | نبود ConnectionString خطای `ValidateOnStart` | خطای روشن در **شروع Host** (`IdentitiesStartupService`) | Migration Bundle هنگام ساخت Context هنوز `--connection` را اعمال نکرده بود و اعتبارسنجی Options جلوی آن را می‌گرفت. اکنون بدون Connection، Provider پیکربندی می‌شود و فقط اجرای Host متوقف می‌شود. |
| 06 | قفل `UPDLOCK, HOLDLOCK` روی عضویت‌ها | **`sp_getapplock` انحصاری با مالکیت تراکنش** | تست هم‌زمانی واقعی نشان داد با Hint، دو مدیر می‌توانستند هم‌زمان یکدیگر را حذف کنند (خواندن جدول Users پیش از قفل). قفل برنامه همه‌ی عملیات کاهش مدیران را سریالی می‌کند و بن‌بست ندارد؛ تست ۸ بار پیاپی موفق. |
| 07 | — | افزوده شد: `IIdentityPermissionService.CheckEndpointAccessAsync` و `IdentityEndpointAccessDecision` | بدون آن، Accessهای ثبت‌شده برای میزبان قابل استفاده نبود (جایگزین `FindEndpointAsync` مرجع). |
| 08 | `ApplicationPart` با `ControllerFeatureProvider` | همان؛ Spike در قالب تست انجام شد | تست «نصب‌شده ولی ثبت‌نشده» با افزودن صریح Assembly به‌عنوان Application Part (مانند Web SDK) هیچ Endpointی نمی‌بیند. |
| 13 | — | `InvariantGlobalization` فقط با `--with-identities` برابر `false` | اجرای واقعی قالب نشان داد `Microsoft.Data.SqlClient` در Invariant Mode کار نمی‌کند (و پیام‌های فارسی هم به داده‌ی Culture نیاز دارند). خروجی بدون Identities بدون تغییر است. |
| 13 | — | پارامتر `FrameworkVersion` قالب `replaces` را `10.0.3` داشت | به `10.1.0` اصلاح شد؛ وگرنه `--FrameworkVersion` اعمال نمی‌شد (اشکال موجود پیش از این کار). |
| 12 | Initializer همگام‌ساز Idempotent هنگام شروع و `BootstrapAdministrator` در Configuration | **`POST {prefix}/initial`**: یک‌باره، فقط روی دیتابیس خالی، محافظت با `SetupKey`، با کشف خودکار همه‌ی Endpointها؛ `IIdentitiesInitializer`، `InitializeOnStartup` و `BootstrapAdministrator` حذف شدند | تصمیم مالک محصول (۲۰۲۶-۱۱-۲۰): همه‌ی منابع و Featureها با یک فراخوانی در دیتابیس باشند و اولین کاربر از خود درخواست گرفته شود. تست‌ها: `Initial_*` (کلید، 409، Rollback، هم‌زمانی). |
