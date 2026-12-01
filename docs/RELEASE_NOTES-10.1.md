# یادداشت انتشار 10.1.0 (پیش‌نویس)

آخرین نسخه‌ی منتشرشده `10.0.3` است. همه‌ی پکیج‌ها و قالب در این نسخه هم‌نسخه (`10.1.0`) هستند.

## ویژگی‌های جدید

- **ماژول Identities** (`Poshteh.Identities` و `Poshteh.Identities.Contracts`): مدیریت کاربر، نقش، Feature و Access روی ASP.NET Core Identity و SQL Server، با یک خط `AddPoshtehIdentities`. بدون Login/Token و بسته به‌صورت پیش‌فرض. راهنما: [Identities-Integration.md](identities/Identities-Integration.md).
- **قالب**: پارامتر `--with-identities`.
- **پردازشگر Outbox** (`AddOutboxProcessor`): تحویل پس‌زمینه‌ی رویدادهای Outbox به `IOutboxEventHandler<TEvent>` با تحویل «حداقل یک بار»، Retry با Backoff، Dead-letter، Lease برای اجرای چندنمونه‌ای و پاک‌سازی دوره‌ای.
- **هسته** (سازگار با قبل): `AddPoshtehApplicationCore`، `AddPoshtehHandlersFrom`، `IBypassUnitOfWork`، `MessageLocalizerAdapter`. `JsonMessageLocalizer` پیام‌های resx ماژول‌ها را هم می‌خواند.

## نیازمند اقدام هنگام ارتقا

- **جدول Outbox تغییر کرده است** (ستون‌های `Status`، `NextAttemptOn`، `LockId`، `LockedUntil`؛ حذف `IsProcessed`). یک Migration بسازید و ردیف‌های قدیمی را طبق [Outbox-Upgrade.md](outbox/Outbox-Upgrade.md) علامت بزنید.
- نام رویداد در Outbox حالا **نام منطقی** است (`[DomainEventName]`، در نبود آن `FullName` نوع) و فقط رویدادهای فهرست مجاز بارگذاری می‌شوند.
- `IOutboxEventHandler` غیرعمومی (نسخه‌ی قدیمی) منسوخ است. از `IOutboxEventHandler<TEvent>` استفاده کنید.
- setter فیلدهای Audit در `BaseEntity` دیگر عمومی نیست (بخش Persistence پایین).
- `StronglyTypedId<T>.ToString()` حالا `sealed` است و فقط مقدار را برمی‌گرداند (مثلاً `5` به‌جای `OrderId { Value = 5 }`). Recordی که خودش `ToString` را بازنویسی کرده بود دیگر کامپایل نمی‌شود.
- پکیج‌های `Poshteh.Core.ModuleKernel` و `Poshteh.Testing.Kit` کدی نداشتند و دیگر منتشر نمی‌شوند. نوع خالی `Poshteh.Endpoint.Api.Class1` هم حذف شده است.

## تغییر رفتاری Pipeline

- ثبت‌های سفارشی `ICommandDispatcher`، `IQueryDispatcher`، `IClock` و … که پیش از `AddApplicationService` انجام شده باشند، دیگر بازنویسی نمی‌شوند. فراخوانی تکراری `AddApplicationService` هم Behaviorها و Handlerها را تکرار نمی‌کند.
- `AddApplicationService` اکنون `IValidator<TRequest>` و `IAsyncValidator<TRequest>` را از Assemblyهای ورودی به‌صورت خودکار ثبت می‌کند. برنامه‌هایی که قبلاً Validator داشتند اما آن را دستی ثبت نکرده بودند، از این نسخه اعتبارسنجی را اجرا خواهند کرد.
- `ValidationBehavior` همه‌ی Validatorهای همگام و ناهمگام را اجرا می‌کند. یک خطا بدون تغییر برگردانده می‌شود و چند خطا با کد `Validation.Multiple` و کد خطاهای جزئی در `Error.Args` بازگردانده می‌شوند.
- `TransactionBehavior` در نتیجه‌ی ناموفق و Exception، `IUnitOfWork.RollbackAsync` را اجرا می‌کند. Unit of Work مبتنی بر EF Core، Change Tracker و رویدادهای دامنه‌ی در انتظار را پاک می‌کند.
- مسیرهای Command، Query و انتشار رویداد از delegate کامپایل‌شده و کش‌شده استفاده می‌کنند تا Reflection تکراری حذف شود.

BenchmarkDotNet روی .NET 10 برای Command Dispatcher، تخصیص حافظه را از **392 B** به **280 B** در هر dispatch و میانگین زمان را از **337.7 ns** به **111.2 ns** کاهش داد (ShortRun؛ اعداد وابسته به سخت‌افزار هستند).

## نگاشت خطا به HTTP

- `ToApiResult` و `BaseApiController` از یک نگاشت مرکزی `ErrorType` استفاده می‌کنند؛ شکل پاسخ ممکن است فرق کند، اما وضعیت HTTP یکسان است.
- Exception پیش‌بینی‌نشده به `Unexpected` و وضعیت **500** نگاشت می‌شود (قبلاً 400 بود). `DomainException` در همه‌ی مسیرها 400 است (قبلاً در یکی از مسیرها 422 بود).
- لغو درخواست کاربر (`OperationCanceledException` با توکن لغوشده) دوباره پرتاب می‌شود و پاسخ خطا یا لاگ Error تولید نمی‌کند.

## تغییرات دامنه و Persistence

- setter فیلدهای Audit در `BaseEntity` دیگر عمومی نیست. `AuditingSaveChangesInterceptor` هنگام ذخیره، `CreatedDate`/`CreatedBy` و `UpdateDate`/`ModifiedBy` را با `IClock` و `ICurrentUser` پر می‌کند. برای ثبت کاربر واقعی، برنامه باید پیاده‌سازی `ICurrentUser` خود را پیش از `AddSqlCommandPersistence` ثبت کند؛ مقدار پیش‌فرض `system` است.
- `AggregateRoot.RowVersion` برای optimistic concurrency اضافه شده است. SQL Server از rowversion بومی و SQLite/PostgreSQL از توکن مدیریت‌شده توسط برنامه استفاده می‌کنند. تعارض هم‌زمانی به `Error.ConcurrencyConflict` از نوع `Conflict` و در HTTP به وضعیت 409 نگاشت می‌شود.
- Hash موجودیت در طول عمر آن ثابت می‌ماند؛ بنابراین اختصاص شناسه‌ی دیتابیس، عضویت قبلی موجودیت در `HashSet` را خراب نمی‌کند.
- overload بدون صفحه‌بندی `IReadRepository.ListAsync` منسوخ و به 100 ردیف محدود شده است. overload جدید `skip`/`take` دارد و حداکثر `take` برابر 500 است.
- قالب به‌جای `EnsureCreated` از Migration اولیه و `Database.Migrate()` استفاده می‌کند و فرمان‌های `dotnet ef` در README قالب مستند شده‌اند.
- دیتابیس پیش‌فرض قالب به‌جای SQLite، **SQL Server** است: LocalDB با Windows Authentication و دیتابیس `<نام برنامه>DB`. با `--with-identities`، Identities هم از همین دیتابیس استفاده می‌کند (Schema `identity`). پروژه‌ی تولیدشده با Identities، `UserSecretsId` هم دارد.

## کیفیت و مخزن

- تست‌های جدید: `Poshteh.Core.Domain.Tests` و `Poshteh.Infra.Data.Sql.Tests` (Unit of Work، Audit، Concurrency، ReadRepository و Outbox روی SQLite، SQL Server و PostgreSQL با Testcontainers).
- CI (`.github/workflows/ci.yml`) همه‌ی تست‌ها را بدون Skip اجرا می‌کند و حداقل ۷۰٪ پوشش خطوط را برای پکیج‌های هسته لازم دارد.
- پوشه‌ی `Framwrok` به `Framework` تغییر نام یافت. پروژه‌ی خالی `Poshteh.Host.Worker` حذف شد.
