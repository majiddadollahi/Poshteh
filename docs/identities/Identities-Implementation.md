# پیاده‌سازی ماژول Poshteh Identities (Gate 3)

تاریخ: ۲۰۲۶-۱۱-۱۲. نسخه: `10.1.0`. مبنا: [ADR](Identities-ADR.md) تأییدشده.

## 1. ساختار

```text
Framework/src/06.Modules/
  Poshteh.Identities.Contracts/      # پکیج عمومی: فقط به Core.Contract و Core.Domain وابسته
    Common/ Users/ Credentials/ Permissions/ Extensibility/ Events/
  Poshteh.Identities/                # پیاده‌سازی (همه internal جز Registration)
    Domain/            User, Role, Feature, Access, RoleFeature, FeatureAccess, AccessStamp, IdentitiesErrors
    Application/       Command/Query/Handler/Validator برای Users, Roles, Features, Accesses, RoleFeatures, Me
                       + Initial (راه‌اندازی یک‌باره)، Permissions (ارزیابی)، Security (Escalation و آخرین مدیر)، Catalog (کاتالوگ)
    Infrastructure/    Persistence (DbContext, Configurations, Migrations, WriteScope)، Caching، Identity، Auditing
    Api/               Controllerها (internal)، Authorization، Catalog (کشف Endpointها)، Conventions، Requests
    Registration/      AddPoshtehIdentities، Options، Validator، StartupService
    Localization/      IdentitiesMessages.resx (انگلیسی) و IdentitiesMessages.fa.resx (فارسی)
Framework/tools/Poshteh.Identities.Design/   # فقط برای ساخت Migration؛ پکیج نمی‌شود
```

سطح عمومی `Poshteh.Identities` دقیقاً سه نوع است و تست معماری آن را کنترل می‌کند: `AddPoshtehIdentities` (`IdentitiesServiceCollectionExtensions`)، `IdentitiesOptions` و `IdentitiesPasswordOptions`.

## 2. تغییرات هسته (افزایشی)

| # | تغییر | فایل |
|---|---|---|
| C1 | `AddApplicationService` با `TryAdd`/`TryAddEnumerable`؛ متدهای تازه‌ی `AddPoshtehApplicationCore()` و `AddPoshtehHandlersFrom(Assembly)` (Validatorها را هم Scan می‌کند) | `Core.ApplicationService/DependencyInjection/ServiceCollectionExtensions.cs` |
| C2 | `AddPoshtehLocalization` تنظیمات را روی یک Instance انباشته می‌کند | همان |
| C3 | `JsonMessageLocalizer` کلیدهای نبود در JSON را از resxهای ثبت‌شده می‌خواند (سازنده‌ی تازه، سازنده‌ی قبلی حفظ شد) | `Localization/Json/JsonMessageLocalizer.cs` |
| C4 | Marker `IBypassUnitOfWork`؛ `TransactionBehavior` برای آن Commit نمی‌کند | `Commands/IBypassUnitOfWork.cs`، `Behaviors/TransactionBehavior.cs` |
| C5 | `AddPoshtehLocalization` یک `IJsonMessageLocalizer` (Adapter روی resx) ثبت می‌کند؛ JSON آن را Replace می‌کند. پس `BaseApiController` در هر دو حالت کار می‌کند | `Localization/MessageLocalizerAdapter.cs` |

Package Validation همه‌ی ۹ پکیج موجود در مقایسه با `10.0.3`: بدون تغییر شکننده. تفاوت رفتاری قابل اعلام: ثبت سفارشی Dispatcher/Clock پیش از `AddApplicationService` حفظ می‌شود و فراخوانی تکراری آن دیگر Behaviorها و Event Handlerها را دو بار ثبت نمی‌کند.

## 3. جریان یک درخواست مدیریتی

1. `[Authorize(Policy = Poshteh.Identities.Administration)]` → `HostPolicyRequirement` → Policy میزبان (`AdministrationPolicyName`). نبود Policy یا Policy ناشناخته: رد (Fail-Closed).
2. `IdentityPermissionFilter`: شناسه‌ی عددی کاربر از Claim (`UserIdClaimType`)؛ نبودش 401. سپس یکی از کلیدهای Action (با `EnforcePermissions`)؛ نبودش 403. پاسخ‌ها به شکل `ApiResponse`.
3. Controller فقط Command/Query می‌سازد و با Dispatcher پشته می‌فرستد (Logging، Validation، ExceptionHandling، Transaction).
4. Validator خطاها را با `ValidationException` (همه با هم) می‌دهد؛ فیلتر بومی‌سازی‌شده فقط روی Controllerهای ماژول، پاسخ 400 می‌سازد.
5. Handler کار را در `IdentitiesWriteScope` انجام می‌دهد: یک تراکنش صریح در Execution Strategy، افزایش `AccessStamps.Version` در همان تراکنش برای تغییرات دسترسی، و پس از Commit: ابطال Cache محلی، رویدادها و Audit.

## 4. ارزیابی دسترسی

- کاربر غیرفعال: هیچ دسترسی. عضو فعال نقش فعال `admin`: همه. بقیه: کلید Featureهای فعال و غیر یتیم در نقش‌های **فعال**.
- Cache سراسری: `AccessCache` (Singleton) با Generation؛ هر Instance هر `AccessStampPollInterval` (پیش‌فرض ۵ ثانیه) نسخه‌ی پایدار را می‌خواند. حداکثر تأخیر ابطال در Instanceهای دیگر همین فاصله است؛ در Instance خودی فوری.
- `CheckEndpointAccessAsync(userId, method, route)` برای Accessهای ثبت‌شده: `Public`، `Authenticated`، `FeatureGated`.

## 5. Endpointها و کلید دسترسی

`{p}` = Prefix (پیش‌فرض `identity`). همه به Policy مدیریتی نیاز دارند جز `me` که Policy خودمراقبتی دارد.

| Route | Method | کلید (یکی کافی است) |
|---|---|---|
| `{p}/users`، `{p}/users/{id}` | GET | `Users.View` یا `Users.ManageRoles` |
| `{p}/users/management`، `{p}/users/search` | GET | `Users.View` |
| `{p}/users/{id}/roles` | GET | `Users.ManageRoles` یا `Users.View` |
| `{p}/users/{id}/roles/{roleId}` | POST، DELETE | `Users.ManageRoles` |
| `{p}/users` | POST | `Users.Create` |
| `{p}/users/{id}` | PUT / DELETE | `Users.Update` / `Users.Delete` |
| `{p}/users/{id}/reset-password` | POST | `Users.ResetPassword` |
| `{p}/users/{id}/activate`، `/deactivate` | POST | `Users.Activate` / `Users.Deactivate` |
| `{p}/roles`، `{p}/roles/{id}` | GET | `Roles.View` (و برای جزئیات `Users.ManageRoles` یا `Roles.ManageFeatures`) |
| `{p}/roles` / `{p}/roles/{id}` | POST / PUT / DELETE | `Roles.Create` / `Roles.Update` / `Roles.Delete` |
| `{p}/roles/{id}/activate`، `/deactivate` | POST | `Roles.Activate` / `Roles.Deactivate` |
| `{p}/roles/{roleId}/users/{userId}` | POST، DELETE | `Users.ManageRoles` |
| `{p}/roles/users/{userId}`، `{p}/roles/{roleId}/users` | GET | `Users.ManageRoles` یا `Roles.View` |
| `{p}/features`، `/tree`، `/{id}`، `/{id}/accesses` | GET | `Permissions.View` |
| `{p}/features`، `/{id}`، `/{id}/accesses` | POST / PUT / DELETE | `Permissions.Create` / `Update` / `Delete` |
| `{p}/accesses`، `/tree`، `/{id}` | GET | `Permissions.View` |
| `{p}/accesses`، `/{id}` | POST / PUT / DELETE | `Permissions.Create` / `Update` / `Delete` |
| `{p}/role-feature/{roleId}/features`، `/all-features-with-selection` | GET | `Roles.ManageFeatures` |
| `{p}/role-feature/{roleId}/features/{featureId}` و `/tree` | POST، DELETE | `Roles.ManageFeatures` |
| `{p}/me` | GET، PUT | فقط شناسه‌ی کاربر |
| `{p}/me/change-password`، `/change-email`، `/accesses`، `/access-version` | POST / GET | فقط شناسه‌ی کاربر (دو مسیر تغییر، رمز فعلی را می‌خواهند) |

همه‌ی کلیدها پیشوند `Identities.` دارند (ثابت‌ها در `IdentityPermissions`). ۵۰ Route (۴۸ Action به‌علاوه‌ی دو Route مشترک کنترلر نقش و کاربر) در Swagger با Prefix نهایی و Schema کامل `ApiResponse<T>` دیده می‌شوند.

## 6. پوشش قابلیت‌های مرجع (سناریو F)

| قابلیت مرجع | وضعیت | تست |
|---|---|---|
| CRUD کاربر، جستجو، فهرست صفحه‌بندی‌شده (سقف ۱۰۰) | پیاده‌سازی و تست‌شده | `UserLifecycle_*` |
| فعال و غیرفعال‌سازی کاربر، Reset مدیریتی رمز (اتمیک) | پیاده‌سازی و تست‌شده | `UsersWithoutPermission_*`، `AuditAndPasswordReset_*` |
| نقش‌ها: CRUD، فعال/غیرفعال، کاربران نقش | پیاده‌سازی و تست‌شده | `RolesFeaturesAndAccesses_*` |
| Feature: CRUD، درخت، بررسی چرخه، Conflict برای فرزند | پیاده‌سازی و تست‌شده | همان |
| Access: CRUD، درخت بر اساس منبع، اتصال به Feature | پیاده‌سازی و تست‌شده | همان |
| تخصیص Feature به نقش (تکی و درختی) | پیاده‌سازی و تست‌شده | همان، `Escalation_*` |
| `me`: پروفایل، تغییر رمز، دسترسی‌ها، نسخه‌ی دسترسی | پیاده‌سازی و تست‌شده | `Me_Endpoints_*` |
| ارزیابی دسترسی، Cache چند Instance | بازطراحی، تست‌شده | `PermissionChanges_ReachOtherInstances_*` |
| کاتالوگ: کشف خودکار همه‌ی Endpointها و Contributorها، نوشتن یک‌باره در دیتابیس خالی | بازطراحی (`POST initial`)، تست‌شده | `Initial_*` |
| اولین مدیر | بازطراحی: در درخواست راه‌اندازی اولیه، محافظت با `SetupKey`، تست‌شده | `Initial_*`، Fixture تست یکپارچه |
| Audit | Extension Point (`IIdentityAuditSink`)، تست‌شده | `AuditAndPasswordReset_*` |
| اعلان ایجاد کاربر | Extension Point (رویداد `IdentityUserCreated`) | نیازمند تست در میزبان |
| `IranianIdentifiers`، `NationalId` | عمداً حذف (تصمیم مالک) | — |
| `change-password` مدیریتی با رمز فعلی | عمداً حذف: با `reset-password` و `me/change-password` پوشش داده شد | — |
| `request-password-reset` ناشناس، تأیید ایمیل | خارج از دامنه (جریان Auth) | — |
| Login، JWT، Refresh Token، Session | خارج از دامنه؛ بررسی رمز با `IIdentityCredentialValidator` | `Contracts_*` |
| Vendor، Buyer، Tenant، `AccountType` | خارج از دامنه (تصمیم مالک) | تست معماری نام‌ها |

### نقص‌های مرجع که رفع شدند (بخش 5 تحلیل)

نقش و کاربر غیرفعال دسترسی نمی‌دهند؛ Escalation و تغییر نقش خود ممنوع؛ آخرین مدیر حتی در درخواست هم‌زمان حفظ می‌شود؛ Cache با Generation؛ حذف Feature دارای فرزند 409؛ Sync کاتالوگ برنامه را نمی‌خواباند؛ سقف صفحه؛ `RegisteredAt` واقعی؛ Reset رمز اتمیک.
