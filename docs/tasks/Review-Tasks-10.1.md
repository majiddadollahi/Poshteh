# تسک‌های بازبینی کد (پیش از و پس از 10.1.0)

منبع: بازبینی دستی کد هسته، لایه‌ی API، زیرساخت داده، ماژول Identities و قالب (۱۴۰۵/۰۸/۲۲). Query Handlerها، پیاده‌سازی Cache، Migrationها و Workflowهای CI کامل بازبینی نشده‌اند.

> ⚠️ تسک‌های T1 و T2 آسیب‌پذیری امنیتی‌اند. تا اصلاح و انتشار، آن‌ها را به‌صورت Issue عمومی در GitHub ثبت نکنید؛ از Security Advisory خصوصی مخزن استفاده کنید.

| # | عنوان | اولویت | نسخه |
|---|---|---|---|
| T1 | جلوگیری از ارتقای دسترسی در Identities | 🔴 بحرانی | 10.1.0 (مانع انتشار) |
| T2 | سخت‌سازی حساب کاربری و ورود | 🟠 بالا | 10.1.0 |
| T3 | نگاشت یکدست خطا به HTTP | 🟠 بالا | 10.1.0 |
| T4 | تکمیل Transactional Outbox | 🟠 بالا | 10.2.0 (ادعای README در 10.1.0) |
| T5 | درستی Pipeline و Unit of Work | 🟡 متوسط | 10.2.0 |
| T6 | پایه‌ی دامنه و Persistence | 🟡 متوسط | 10.2.0 |
| T7 | پوشش تست | 🟡 متوسط | 10.2.0 |
| T8 | آراستگی مخزن و پکیج‌ها | 🟢 پایین | 10.1.0 / 10.2.0 |

---

## T1 — جلوگیری از ارتقای دسترسی در Identities 🔴

**وضعیت:** ✅ انجام شد و با تست‌های Integration روی SQL Server تأیید شد (۱۴۰۵/۰۸/۲۲).

**مشکل**
1. بررسی «آیا انجام‌دهنده اجازه دارد روی این کاربر عمل کند» فقط در تغییر نقش‌ها وجود دارد. کاربر غیرمدیر با مجوزهای زیر می‌تواند روی حساب مدیر عمل کند:
   - `Users.ResetPassword`: رمز مدیر را عوض و حساب را تصاحب می‌کند.
   - `Users.Update`: ایمیل مدیر را عوض می‌کند (اگر بازیابی حساب در Host با ایمیل باشد، تصاحب حساب).
   - `Users.Deactivate` / `Users.Delete`: همه‌ی مدیرها جز آخرین را از کار می‌اندازد.
2. مدیریت Access و Feature هیچ Guardی ندارد. دارنده‌ی `Permissions.Update` می‌تواند `Mode` یک Access را `Public` کند یا Accessهای حساس را به Featureی وصل کند که خودش دارد، و احراز مجوز را دور بزند.

**فایل‌ها**
- `Framework/src/06.Modules/Poshteh.Identities/Application/Security/IdentitiesAccessGuard.cs`
- `Application/Users/Commands/`: `ResetUserPasswordCommandHandler`، `UpdateUserCommandHandler`، `SetUserActiveCommandHandler`، `DeleteUserCommandHandler`
- `Application/Accesses/Commands/SaveAccessCommandHandler.cs`، `DeleteAccessCommandHandler.cs`
- `Application/Features/Commands/SaveFeatureCommandHandler.cs`، `ReplaceFeatureAccessesCommandHandler.cs`، `DeleteFeatureCommandHandler.cs`

**کار**
- متد `CanManageUserAsync(actorUserId, targetUserId)` به Guard اضافه شود. کاربر غیرمدیر نمی‌تواند روی کاربری عمل کند که:
  - مدیر است یا نقش سیستمی دارد؛
  - Featureی دارد که خود انجام‌دهنده ندارد.
- این بررسی در هر چهار Handler کاربر، داخل همان تراکنش، اجرا شود.
- برای Access و Feature:
  - تغییر `Mode` به `Public` و حذف یا تغییر Accessهای متصل به Featureهای حساس فقط برای مدیر مجاز باشد؛
  - وصل کردن Access به Feature فقط وقتی مجاز باشد که انجام‌دهنده همه‌ی Featureهای فعلی آن Access را داشته باشد.
  - (راه ساده‌تر: همه‌ی `Permissions.*` فقط برای مدیر.)
- ADR-06 به‌روزرسانی شود.

**معیار پذیرش**
- کاربر غیرمدیر با هر یک از مجوزهای بالا روی کاربر مدیر خطای `403` با کد مشخص می‌گیرد.
- کاربر غیرمدیر نمی‌تواند Accessی را Public کند یا به Feature خودش وصل کند.
- رفتار مدیر تغییری نمی‌کند.
- برای هر سناریو یک تست Integration وجود دارد.

---

## T2 — سخت‌سازی حساب کاربری و ورود 🟠

**وضعیت:** ✅ انجام شد و با تست‌های واحد و Integration روی SQL Server (LocalDB) تأیید شد (۱۴۰۵/۰۸/۲۲).
- `IdentityCredentialValidator`: هش ساختگی برای کاربر ناموجود؛ `LockedOut`/`Inactive` فقط با رمز درست؛ تلاش ناموفق روی حساب قفل شمرده نمی‌شود.
- `PUT me` با `UpdateMyProfileRequest`/`UpdateMyProfileCommand` بدون ایمیل؛ `POST me/change-email` (`ChangeMyEmailCommand`) با رمز فعلی، که ایمیل را تأییدنشده و Security Stamp را عوض می‌کند.
- گزینه‌ی `IdentitiesOptions.RequireUniqueEmail` (پیش‌فرض `false` برای سازگاری).
- `ProfilePictureUrl` فقط مطلق `https` (کد `Identities.Validation.ProfilePictureUrlInvalid`)، هم در `me` و هم در API مدیریتی.
- `reset-password` روی خود کاربر برای همه رد می‌شود (`Identities.Permission.SelfPasswordReset.Forbidden`، 403).
- بخش «4.1. امنیت در Host» در `Identities-Integration.md`.
- باقی‌مانده: حساب موجود با رمز اشتباه یک نوشتن DB (شمارش تلاش ناموفق) بیشتر از کاربر ناموجود دارد؛ در سند Integration مستند شد.

**مشکل**
1. **شناسایی کاربر (Enumeration)** در `IdentityCredentialValidator`:
   - برای نام کاربری ناموجود هشی محاسبه نمی‌شود و تفاوت زمانی وجود حساب را لو می‌دهد.
   - `LockedOut` پیش از بررسی رمز برمی‌گردد، پس وجود حساب را لو می‌دهد.
2. **تغییر ایمیل بدون احراز دوباره:** `PUT /me` ایمیل را بدون رمز فعلی یا تأیید ایمیل عوض می‌کند. `RequireUniqueEmail = false` هم هست.
3. **`ProfilePictureUrl`:** scheme آن بررسی نمی‌شود و `javascript:` پذیرفته می‌شود (خطر Stored XSS در Frontend).
4. **ریست رمز خود کاربر:** `Users.ResetPassword` روی خود کاربر هم کار می‌کند و رمز فعلی را دور می‌زند.
5. **مستندات:** تأخیر لغو دسترسی (تا `AccessStampPollInterval`) و لزوم بررسی Security Stamp در Host مستند نشده‌اند.

**فایل‌ها**
- `Application/Users/IdentityCredentialValidator.cs`
- `Api/Controllers/MeController.cs`، `Application/Users/Commands/UpdateUserCommandValidator.cs`، `CreateUserCommandValidator.cs`
- `Registration/IdentitiesServiceCollectionExtensions.cs`
- `docs/identities/Identities-Integration.md`

**کار**
- برای کاربر ناموجود یک هش ساختگی با همان الگوریتم محاسبه شود.
- `LockedOut` فقط پس از رمز درست گزارش شود، یا به بیرون مثل `InvalidCredentials` دیده شود.
- برای `/me` یک درخواست جدا ساخته شود که ایمیل نداشته باشد، یا تغییر ایمیل `CurrentPassword` بخواهد.
- گزینه‌ی `RequireUniqueEmail` قابل تنظیم شود.
- `ProfilePictureUrl` فقط آدرس مطلق `https` باشد.
- `ResetPassword` روی خود کاربر رد شود و کاربر به `me/change-password` هدایت شود.
- بخش «امنیت در Host» به سند Integration اضافه شود: بررسی Security Stamp، تأخیر لغو دسترسی و Rate Limiting روی Login.

**معیار پذیرش**
- زمان پاسخ برای کاربر ناموجود و رمز اشتباه در یک محدوده است (تست با اندازه‌گیری میانگین).
- هیچ پاسخی به کاربر ناشناس وجود حساب را لو نمی‌دهد.
- `javascript:` و `http:` در `ProfilePictureUrl` خطای اعتبارسنجی می‌گیرند.

---

## T3 — نگاشت یکدست خطا به HTTP 🟠

**وضعیت:** ✅ انجام شد؛ نگاشت واحد `ErrorType`، پاسخ 500 برای خطای غیرمنتظره و رفتار صحیح cancellation با تست واحد تأیید شد (۱۴۰۵/۰۸/۲۲).

**مشکل**
1. Exception غیرمنتظره در `ExceptionHandlingBehavior` به کد `ApplicationException.Unhandled` تبدیل و به‌جای `500` با `400` برگردانده می‌شود.
2. دو نگاشت ناسازگار وجود دارد: `ResultEndpointExtensions.ResolveStatusCode` و `ApiErrorStatusCodes.Resolve`.
   - `DomainException` در اولی 422 و در دومی 400 است.
   - حساسیت به حروف و قواعد Unauthorized/Forbidden با هم فرق دارند.
   - تشخیص با جستجوی زیررشته در کد خطا شکننده است.
3. `OperationCanceledException` (قطع اتصال کاربر) با سطح Error لاگ و به «خطای غیرمنتظره» تبدیل می‌شود.
4. `BaseController` (ProblemDetails) و `BaseApiController` (`ApiResponse`) دو شکل پاسخ متفاوت دارند.

**فایل‌ها**
- `Framework/src/01.Core/Poshteh.Core.Domain/Error.cs`
- `Framework/src/01.Core/Poshteh.Core.ApplicationService/Behaviors/ExceptionHandlingBehavior.cs`
- `Framework/src/03.Endpoints/Poshteh.Endpoint.Api/Results/ResultEndpointExtensions.cs`
- `Framework/src/03.Endpoints/Poshteh.Endpoint.Api/Responses/ApiErrorStatusCodes.cs`
- `Controllers/BaseController.cs`، `Controllers/BaseApiController.cs`

**کار**
- `ErrorType` (Validation، NotFound، Conflict، Unauthorized، Forbidden، Failure، Unexpected) به `Error` اضافه شود. پیش‌فرض آن برای سازگاری با قبل از روی کد استنتاج شود.
- یک نگاشت واحد `ErrorType → StatusCode` ساخته شود و هر دو مسیر از آن استفاده کنند.
- خطای Unexpected ← `500`.
- `OperationCanceledException` وقتی توکن لغو شده دوباره پرتاب شود، نه اینکه به Result تبدیل شود.
- در مستندات یکی از دو شکل پاسخ «پیشنهادی» اعلام شود.

**معیار پذیرش**
- Exception در Handler ← پاسخ `500` در هر دو Base Controller.
- تست واحد جدول نگاشت را کامل پوشش می‌دهد.
- رفتار کدهای موجود (`*.NotFound`، `*.Conflict`) تغییر نمی‌کند.

---

## T4 — تکمیل Transactional Outbox 🟠

**وضعیت:** ✅ انجام شد (هر دو بخش 10.1.0 و 10.2.0). با ۱۷ تست روی SQLite و SQL Server (LocalDB) تأیید شد، و اجرای واقعی نمونه‌ی Ordering تحویل از Outbox را نشان داد (۱۴۰۵/۰۸/۲۲).
- `OutboxDispatcher` و `OutboxProcessor` (`BackgroundService`) در `Poshteh.Infra.Data.Sql.Command`، فعال‌شونده با `AddOutboxProcessor`؛ فقط از `ExecuteUpdate`/`ExecuteDelete` استفاده می‌کنند و به Provider خاصی وابسته نیستند.
- Lease با UPDATE شرطی (`LockId`، `LockedUntil`)، Retry با Backoff دوبرابرشونده، Dead-letter پس از `MaxAttempts`، آزادسازی Lease هنگام توقف، و پاک‌سازی با `RetentionPeriod`.
- `OutboxEventTypeRegistry`: نام منطقی (`[DomainEventName]` یا `FullName`) و Allowlist؛ نام ناشناخته یا Payload خراب ← Dead-letter کنترل‌شده، بدون `Type.GetType`.
- جداسازی مسیرها: `IDomainEventHandler<T>` درون‌پردازشی، `IOutboxEventHandler<T>` (جدید، در Core.Contract) از Outbox؛ `OutboxEventContext.EventId` کلید Idempotency است. اسکن `AddApplicationService` Handlerهای Outbox را هم ثبت می‌کند.
- **تغییر شِما:** `IsProcessed` ← `Status`، به‌علاوه‌ی `NextAttemptOn`، `LockId` و `LockedUntil`. راهنمای Migration در `docs/outbox/Outbox-Upgrade.md` است.
- README، PACKAGE.md و نمونه‌ی Ordering به‌روز شدند.
- باقی‌مانده: تحویل «حداقل یک بار» است، نه «دقیقاً یک بار» (در سند توضیح داده شده). Payload رمزنگاری نمی‌شود؛ فقط Retention دارد. `Host.Worker` (پروژه‌ی خالی) در T8 حذف شد؛ پردازشگر در Host مصرف‌کننده ثبت می‌شود.

**مشکل**
1. ردیف‌های `OutboxEvents` نوشته می‌شوند ولی هیچ پردازشگری وجود ندارد (`Poshteh.Host.Worker` خالی است). جدول بی‌پایان رشد می‌کند.
2. رویدادها هم‌زمان درون‌پردازشی ارسال می‌شوند. با اضافه شدن پردازشگر، هر رویداد دو بار تحویل داده می‌شود.
3. نوع رویداد با `AssemblyQualifiedName` ذخیره می‌شود. خواندن آن با `Type.GetType` خطر Deserialization ناامن دارد.
4. محتوای رویداد (احتمالاً با اطلاعات شخصی) به‌صورت متن ساده ذخیره می‌شود و سیاست نگه‌داری ندارد.
5. README آن را ویژگی کامل معرفی کرده است.

**فایل‌ها**
- `Framework/src/02.Infra/Poshteh.Infra.Data.Sql.Command/DBContexts/BaseCommandDbContext.cs`
- `Framework/src/02.Infra/Poshteh.Infra.Data.Sql.Command/Outbox/*`
- `Framework/src/02.Infra/Poshteh.Infra.Data.Sql.Command/Shared/UnitOfWork.cs`
- `Framework/src/04.Host/Poshteh.Host.Worker/`
- `README.md`

**کار**
- **فوری (10.1.0):** README اصلاح شود: «رویدادها در Outbox ثبت می‌شوند؛ پردازشگر در نسخه‌ی بعد».
- **10.2.0:**
  - `OutboxProcessor` به شکل `BackgroundService` ساخته شود، با این ویژگی‌ها:
    - قفل ردیف یا Lease برای اجرای چندنمونه‌ای؛
    - Retry با Backoff و سقف تکرار؛
    - انتقال رویدادهای شکست‌خورده به وضعیت Dead-letter.
  - نوع رویداد با نام منطقی ثبت‌شده و یک Allowlist (`EventTypeRegistry`) شناسایی شود، نه `Type.GetType`.
  - مشخص شود هر Handler درون‌پردازشی است یا از Outbox تغذیه می‌شود، تا تحویل تکراری نباشد.
  - برای Handlerها `EventId` به عنوان کلید Idempotency در دسترس باشد.
  - پاک‌سازی دوره‌ای ردیف‌های پردازش‌شده انجام شود (گزینه‌ی `RetentionPeriod`).

**معیار پذیرش**
- تست Integration: رویداد پس از Commit دقیقاً یک بار به Handler می‌رسد. این شامل Restart پردازشگر و دو نمونه‌ی هم‌زمان هم می‌شود.
- نوع ثبت‌نشده در Outbox خطای کنترل‌شده می‌دهد، نه بارگذاری Type.

---

## T5 — درستی Pipeline و Unit of Work 🟡

**وضعیت:** ✅ انجام شد — اسکن خودکار Validatorهای همگام و ناهمگام، rollback تغییرات Track‌شده، کش delegateهای Dispatcher/Event Bus و تجمیع خطاهای اعتبارسنجی پیاده‌سازی و تست شد. BenchmarkDotNet نیز کاهش تخصیص حافظه‌ی dispatch از 392 به 280 بایت در هر فراخوانی را نشان داد.

**مشکل**
1. `AddApplicationService` هیچ `IValidator` را ثبت نمی‌کند (`includeValidators: false`). در پروژه‌های قالب، `ValidationBehavior` بی‌صدا هیچ کاری نمی‌کند.
2. وقتی Command شکست می‌خورد، تغییرات Track‌شده در DbContext Scoped می‌مانند و Command بعدی در همان Scope آن‌ها را ذخیره می‌کند.
3. `CommandDispatcher` و `QueryDispatcher` در هر فراخوانی `MakeGenericMethod` و `Invoke` اجرا می‌کنند. `InMemoryEventBus` در هر Publish `GetMethods()` را صدا می‌زند.
4. `ValidationBehavior` فقط اولین خطا را برمی‌گرداند و Validator ناهمگام (async) پشتیبانی نمی‌شود.

**فایل‌ها**
- `Framework/src/01.Core/Poshteh.Core.ApplicationService/DependencyInjection/ServiceCollectionExtensions.cs`
- `Behaviors/TransactionBehavior.cs`، `Behaviors/ValidationBehavior.cs`
- `Commands/CommandDispatcher.cs`، `Queries/QueryDispatcher.cs`، `Events/IEventBus.cs`

**کار**
- Validatorها در `AddApplicationService` هم اسکن شوند. اگر این تغییر رفتاری است، در یادداشت انتشار اعلام شود.
- در شکست Command، `ChangeTracker.Clear()` اجرا شود، یا `IUnitOfWork.Rollback()` اضافه و در `TransactionBehavior` صدا زده شود.
- Delegate کامپایل‌شده برای هر جفت (Request, Response) در `ConcurrentDictionary` cache شود.
- `IAsyncValidator<T>` اضافه شود و همه‌ی خطاها جمع‌آوری شوند.

**معیار پذیرش**
- Validator تعریف‌شده در پروژه‌ی قالب بدون ثبت دستی اجرا می‌شود.
- تست: Command ناموفق و سپس Command موفق در یک Scope؛ تغییرات اولی ذخیره نمی‌شوند.
- Benchmark ساده (BenchmarkDotNet) کاهش تخصیص حافظه‌ی Dispatcher را نشان می‌دهد.

---

## T6 — پایه‌ی دامنه و Persistence 🟡

**وضعیت:** ✅ انجام شد — Audit خودکار با `ICurrentUser`/`IClock`، توکن هم‌زمانی Aggregate، نگاشت Conflict، Hash پایدار، صفحه‌بندی محدود ReadRepository و Migration واقعی قالب پیاده‌سازی و تست شد.

**مشکل**
1. فیلدهای Audit در `BaseEntity` (`CreatedBy`، `CreatedDate`، `ModifiedBy`، `UpdateDate`) setter عمومی دارند و هیچ‌جا خودکار پر نمی‌شوند.
2. در هسته Concurrency Token وجود ندارد.
3. `GetHashCode` پس از اختصاص `Id` عوض می‌شود. Entity که پیش از ذخیره در `HashSet` باشد، پس از ذخیره گم می‌شود.
4. `ReadRepository.ListAsync` محدودیت تعداد ندارد (خطر DoS روی جدول بزرگ).
5. قالب برای دیتابیس اپلیکیشن به‌جای Migration از `EnsureCreated` استفاده می‌کند.
6. `BaseCommandDbContext` به‌جای `IClock` از `DateTime.UtcNow` استفاده می‌کند.

**فایل‌ها**
- `Framework/src/01.Core/Poshteh.Core.Domain/BaseEntity.cs`
- `DBContexts/BaseCommandDbContext.cs`
- `Repositories/ReadRepository.cs`
- `Program.cs` در هر دو حالت قالب

**کار**
- `AuditingSaveChangesInterceptor` ساخته شود که با `ICurrentUser` و `IClock` فیلدها را پر کند. setterها `protected internal` شوند.
- `RowVersion` اختیاری در `AggregateRoot` اضافه شود (`IsRowVersion`)، و `DbUpdateConcurrencyException` به خطای `Conflict` نگاشت شود.
- برای Entityهای ذخیره‌نشده، `GetHashCode` از هویت مرجع (Reference) استفاده کند، یا رفتار فعلی مستند شود.
- `ListAsync` با `skip`/`take` و سقف پیش‌فرض به‌روز شود، یا منسوخ (Obsolete) اعلام شود.
- قالب به Migration مهاجرت کند و در Development دستور `dotnet ef` در README قالب آمده باشد.

**معیار پذیرش**
- تست: ذخیره‌ی Aggregate فیلدهای Audit را با کاربر و زمان جاری پر می‌کند.
- دو به‌روزرسانی هم‌زمان یک Aggregate ← دومی `409`.

---

## T7 — پوشش تست 🟡

**وضعیت:** ✅ انجام شد (۱۴۰۵/۰۸/۲۲). اجرای محلی همانند CI (Release، Coverlet، `POSHTEH_REQUIRE_DATABASES=1`): ۲۸۹ تست موفق، ۰ Skip، ۰ ناموفق.
- `Poshteh.Core.Domain.Tests` (۳۸ تست): Equality و Hash موجودیت، رویدادها، `ValueObject`، `Enumeration`، `StronglyTypedId`، `Result`/`Error`/`ErrorType`، `Specification`. پوشش خطوط `Core.Domain`: ۹۹٪.
  - یافته و اصلاح: `StronglyTypedId.ToString()` در Recordهای مشتق اعمال نمی‌شد (خروجی `OrderId { Value = 5 }` بود)؛ `sealed` شد.
  - یافته‌ی اصلاح‌نشده: `Enumeration.CompareTo` دو نوع متفاوت با مقدار برابر را مساوی (۰) می‌داند، در حالی که `Equals` آن‌ها را نابرابر می‌داند.
- `Poshteh.Infra.Data.Sql.Tests` (۳۶ تست): UoW، Audit، Concurrency، `ReadRepository`، ثبت سمت خواندن و Outbox، روی SQLite، SQL Server و **PostgreSQL**.
- `tests/Shared/DatabaseServers.cs`: Connection String از محیط (`POSHTEH_SQL`، `POSHTEH_POSTGRES`)، و در نبود آن **Testcontainers** (`mssql/server:2022-latest`، `postgres:18`). همین مسیر برای Identities هم به کار می‌رود.
- CI جدید `.github/workflows/ci.yml`: SQL Server و PostgreSQL به‌صورت Service Container، `POSHTEH_REQUIRE_DATABASES=1` (نبود دیتابیس ← شکست، نه Skip)، مرحله‌ای که با هر تست Skip‌شده شکست می‌خورد، خلاصه‌ی پوشش و آپلود TRX و Cobertura. در `publish-nuget.yml` هم Testcontainers با همین متغیر اجرا می‌شود.
- Coverlet (`coverlet.msbuild`) در `Directory.Build.targets` با `-p:CollectCoverage=true` فعال می‌شود. آستانه‌ی ۷۰٪ خطوط برای هر پکیج هسته: Domain ۹۹٪، ApplicationService ۸۶٪، Calendar ۸۹٪، Endpoint.Api ۷۲٪، Infra Command ۸۲٪، Infra Query ۸۸٪. اجرای آزمایشی با آستانه‌ی ۹۵٪ شکست خورد، پس دروازه کار می‌کند.
- تست‌های امنیتی T1 و T2 از قبل در `Poshteh.Identities.IntegrationTests` بودند و اکنون در CI اجرا می‌شوند.
- باقی‌مانده:
  - `Endpoint.Api` پروژه‌ی تست جدا ندارد؛ تست‌هایش در `Core.ApplicationService.Tests` است و پوشش آن (۷۲٪) نزدیک آستانه است.
  - Workflow جدید هنوز روی GitHub اجرا نشده است.

**مشکل**
- برای `Core.Domain`، `Infra.Data.Sql.*`، Outbox و `Endpoint.Api` پروژه‌ی تست مستقل وجود ندارد.
- تست Integration در CI اجرا نمی‌شود (Skip).

**کار**
- پروژه‌ی `Poshteh.Core.Domain.Tests` (Equality، `ValueObject`، `Specification`، `Result`) ساخته شود.
- پروژه‌ی `Poshteh.Infra.Data.Sql.Tests` با Testcontainers (SQL Server و PostgreSQL) برای UoW، Outbox و Audit ساخته شود.
- SQL Server در GitHub Actions به‌صورت Service Container اجرا شود تا تست‌های Integration در CI هم اجرا شوند.
- گزارش پوشش با Coverlet و حداقل آستانه برای پکیج‌های هسته اضافه شود.
- تست‌های امنیتی T1 و T2 به مجموعه‌ی Integration اضافه شوند.

**معیار پذیرش**
- CI هم تست‌های واحد و هم Integration را بدون Skip اجرا می‌کند.
- پوشش خطوط پکیج‌های هسته از آستانه‌ی توافق‌شده (پیشنهاد: ۷۰٪) بالاتر است.

---

## T8 — آراستگی مخزن و پکیج‌ها 🟢

**مشکل**
1. نام پوشه‌ها غلط املایی دارد: `Framwrok` و `Extentions`.
2. `Framework/src/03.Endpoints/Poshteh.Endpoint.Api/Class1.cs` خالی است و داخل پکیج منتشر می‌شود.
3. `Poshteh.Core.ModuleKernel` و `Poshteh.Host.Worker` بدون کد هستند ولی بسته‌بندی یا ساخته می‌شوند.
4. پوشه‌های `github/` و `.github/` هر دو در ریشه وجود دارند.

**کار**
- **10.1.0:** `Class1.cs` حذف شود. برای `ModuleKernel` تا داشتن کد `IsPackable=false` گذاشته شود.
- **10.2.0:** پوشه‌ها به `Framework` و `Extensions` تغییر نام داده شوند (مسیرهای Workflow، `.slnx`، اسکریپت‌ها و مستندات هم به‌روز شوند). پوشه‌ی تکراری `github/` بررسی و حذف شود.

**معیار پذیرش**
- `dotnet pack` هیچ پکیج خالی یا نوع `Class1` تولید نمی‌کند.
- Build و Workflowها پس از تغییر نام سبز هستند.

**وضعیت:** ✅ انجام شد (هر دو بخش 10.1.0 و 10.2.0؛ ۱۴۰۵/۰۸/۲۲).
- `Class1.cs` از `Poshteh.Endpoint.Api` حذف شد. DLL پکیج دیگر نوع `Class1` ندارد.
- `Poshteh.Core.ModuleKernel` و `Poshteh.Testing.Kit` (هر دو بدون کد) با `IsPackable=false` دیگر پکیج نمی‌شوند. خروجی `dotnet pack`: ۱۱ پکیج، بدون پکیج خالی. نسخه‌های قبلی این دو در nuget.org باید دستی Unlist یا Deprecate شوند.
- `Poshteh.Host.Worker` (فقط `return;`) از مخزن و `.slnx` حذف شد. ارجاع بی‌استفاده‌ی `Host.Web` به `ModuleKernel` هم حذف شد.
- `Framwrok` با `git mv` به `Framework` تغییر نام یافت. مسیرهای `ci.yml` و `publish-nuget.yml`، README‌ها، `PACKAGE.md` و مستندات `docs/` به‌روز شد. `.slnx` و اسکریپت‌ها مسیر نسبی دارند و تغییری لازم نداشتند.
- `Extentions/` فقط یک پوشه‌ی خالی و Track‌نشده بود. به‌جای تغییر نام حذف شد و از README هم برداشته شد.
- پوشه‌ی تکراری `github/` (نسخه‌ی قدیمی `publish-nuget.yml` که GitHub آن را اجرا نمی‌کرد) حذف شد.
- تأیید: Build در Release بدون خطا انجام شد. اجرای محلی همانند CI: ۲۸۹ تست موفق، ۰ Skip، آستانه‌های پوشش برقرار.
- باقی‌مانده: Workflowها پس از تغییر نام هنوز روی GitHub اجرا نشده‌اند. پوشه‌ی مرجع قدیمی `Identities/`، سندهای پرامپت و امکان‌سنجی و سند تحلیل Gate 1 به درخواست مالک از مخزن حذف شدند.
