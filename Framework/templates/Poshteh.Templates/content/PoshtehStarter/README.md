# PoshtehStarter

این اپلیکیشن با قالب `dotnet new poshteh` ساخته شده و بر پایه‌ی چارچوب **پوشته (Poshteh)** است: DDD، CQRS (جدا بودن سمت نوشتن و خواندن)، Unit of Work با Transactional Outbox و نگاشت یکسان `Result` به HTTP.

## پیش‌نیازها

- .NET SDK `10.0.302` یا بالاتر از سری 10.0 (طبق `global.json`)
- پکیج‌های `Poshteh.*` از nuget.org دریافت می‌شوند و تنظیم دیگری لازم نیست. نسخه‌ی آن‌ها در `PoshtehFrameworkVersion` داخل [Directory.Packages.props](Directory.Packages.props) مشخص شده است.

## ساخت، تست و اجرا

<!--#if (ModularMonolith) -->
```bash
dotnet build
dotnet test
dotnet run --project src/04.Host/PoshtehStarter.Host.Web
```

<!--#else -->
```bash
dotnet build
dotnet test
dotnet run --project src/03.Endpoints/PoshtehStarter.Endpoint.Api
```

<!--#endif -->
- برنامه روی `http://localhost:5080` اجرا می‌شود و مرورگر مستقیم روی **Swagger UI** (`/swagger`) باز می‌شود.
- Swagger فقط در محیط `Development` فعال است. این محیط در `launchSettings.json` تنظیم شده است.
- دیتابیس SQL Server در `ConnectionStrings:Default` تنظیم شده است. پیش‌فرض LocalDB با Windows Authentication و دیتابیس `PoshtehStarterDB` است. برنامه در اولین اجرا دیتابیس را می‌سازد و Migrationها را اعمال می‌کند. برای سرور دیگر فقط رشته‌ی اتصال را عوض کنید.
<!--#if (ModularMonolith) -->
- نمونه‌ی همه‌ی درخواست‌ها در [PoshtehStarter.Host.Web.http](src/04.Host/PoshtehStarter.Host.Web/PoshtehStarter.Host.Web.http) آمده است.
<!--#else -->
- نمونه‌ی همه‌ی درخواست‌ها در [PoshtehStarter.Endpoint.Api.http](src/03.Endpoints/PoshtehStarter.Endpoint.Api/PoshtehStarter.Endpoint.Api.http) آمده است.
<!--#endif -->

## API نمونه (CRUD سفارش)

| متد | مسیر | توضیح |
|---|---|---|
| `GET` | `/api/orders` | فهرست با فیلتر، مرتب‌سازی و صفحه‌بندی |
| `GET` | `/api/orders/{id}` | یک سفارش با اقلام آن (404 اگر نباشد) |
| `POST` | `/api/orders` | ایجاد؛ شناسه‌ی سفارش را برمی‌گرداند |
| `PUT` | `/api/orders/{id}` | جایگزینی نام مشتری و اقلام |
| `DELETE` | `/api/orders/{id}` | حذف سفارش و اقلام آن |

پارامترهای Query String در `GET /api/orders` (همه اختیاری):

| پارامتر | توضیح |
|---|---|
| `customerName` | بخشی از نام مشتری |
| `productName` | بخشی از نام یکی از کالاهای سفارش |
| `createdFrom` / `createdTo` | بازه‌ی تاریخ ایجاد (UTC) |
| `sortBy` | `Id` (پیش‌فرض)، `CustomerName` یا `CreatedDate` |
| `descending` | `true` برای مرتب‌سازی نزولی |
| `page` | شماره‌ی صفحه، از 1 (پیش‌فرض 1) |
| `pageSize` | 1 تا 100 (پیش‌فرض 10) |

پاسخ فهرست به این شکل است:

```json
{ "items": [ ... ], "page": 1, "pageSize": 10, "totalCount": 42, "totalPages": 5, "hasPreviousPage": false, "hasNextPage": true }
```

**خطاها** با قالب پیشنهادی ProblemDetails برگردانده می‌شوند و وضعیت HTTP از `ErrorType` می‌آید: `NotFound` → 404، `Validation` → 422، `Unauthorized` → 401، `Forbidden` → 403، `Conflict` → 409، `Failure` → 400 و `Unexpected` → 500. برای خطاهای جدید نوع را صریح در `Error` مشخص کنید؛ کدهای قدیمی همچنان از روی نام کد استنتاج می‌شوند.

<!--#if (WithIdentities) -->
## ماژول Identities (مدیریت کاربر، نقش، قابلیت و دسترسی)

این برنامه با `--with-identities` ساخته شده و پکیج `Poshteh.Identities` را دارد. همه‌ی ثبت‌ها با یک خط `AddPoshtehIdentities` در `Program.cs` انجام می‌شود و APIها زیر `/identity` هستند (قابل تغییر با `Identities:RoutePrefix` در `appsettings.json`).

**۱. دیتابیس (SQL Server).** رشته‌ی اتصال در `ConnectionStrings:Identities` است. پیش‌فرض همان دیتابیس برنامه (`PoshtehStarterDB`) است و جدول‌های Identities در Schema جدای `identity` ساخته می‌شوند. در محیط `Development`، `appsettings.Development.json` Migrationها را هنگام شروع اعمال می‌کند. در Production این کار را **نکنید**؛ به‌جای آن:

```bash
dotnet add package Microsoft.EntityFrameworkCore.Design   # فقط برای ابزار ef
dotnet ef migrations script --idempotent --context IdentitiesDbContext -o identities.sql
dotnet ef migrations bundle --context IdentitiesDbContext -o efbundle   # سپس: ./efbundle --connection "<conn>"
```

**۲. راه‌اندازی اولیه و اولین مدیر.** دیتابیس پس از Migration خالی است. یک بار `POST /identity/initial` را صدا بزنید (مثلاً از Swagger). در یک تراکنش این‌ها را می‌سازد:

- همه‌ی Endpointهای برنامه به‌عنوان Access (منبع). هر Controller شما یک Feature هم‌نام می‌گیرد که همه‌ی Actionهایش زیر آن هستند. Endpointهای `[AllowAnonymous]` عمومی (`Public`) ثبت می‌شوند.
- همه‌ی Featureها (Featureهای خود ماژول و هر `IIdentityPermissionCatalogContributor`).
- نقش‌های سیستمی `admin`، `developer` و `public`.
- کاربری که در درخواست می‌فرستید، به‌عنوان عضو `admin` و `developer`.

```json
{
  "setupKey": "<Identities:SetupKey>",
  "userName": "admin",
  "password": "<a strong password>",
  "firstName": "System",
  "lastName": "Administrator",
  "email": null
}
```

- **کلید:** این Endpoint با `Identities:SetupKey` محافظت می‌شود. قالب یک کلید تصادفی مخصوص همین برنامه در `appsettings.Development.json` گذاشته است. بدون کلید تنظیم‌شده Endpoint غیرفعال است (403) و با کلید اشتباه هم 403 می‌دهد.
- **فقط یک بار:** اگر از قبل هر کاربر، نقش، Feature یا Accessی در دیتابیس باشد، 409 می‌دهد و تعداد موجود را می‌گوید.
- **وضعیت:** `GET /identity/initial` می‌گوید دیتابیس راه‌اندازی شده یا نه.
- **Production:** کلید را از Secret یا متغیر محیطی بدهید (`Identities__SetupKey`، حداقل ۱۶ کاراکتر)، راه‌اندازی را انجام دهید و بعد کلید را حذف کنید.

رمز باید با قواعد `Identities:Password` بخواند: پیش‌فرض حداقل ۱۲ کاراکتر، با رقم، حرف کوچک و حرف بزرگ.

**۳. احراز هویت.** ماژول Login و Token ندارد. `Authentication/NoAuthenticationHandler.cs` فقط جانگهدار است و تا جایگزین شدن، همه‌ی APIهای `/identity` پاسخ **401** می‌دهند (بسته، هرگز باز). Scheme واقعی خود (مثلاً JWT) را در `Program.cs` ثبت کنید، در Login از `IIdentityCredentialValidator` برای بررسی رمز استفاده کنید و شناسه‌ی عددی کاربر را در Claim `NameIdentifier` قرار دهید. Policy `IdentityAdmin` را هم مطابق نیاز سخت‌گیرانه‌تر کنید. روی Endpoint Login محدودیت نرخ (Rate Limiting) بگذارید و Security Stamp کاربر را در Token بررسی کنید تا تغییر رمز یا غیرفعال‌سازی نشست‌های قبلی را باطل کند.

**۴. مجوزها.** علاوه بر Policy، هر API کلید دسترسی خودش (`Identities.Users.View` و …) را لازم دارد. اعضای نقش‌های `admin` و `developer` همه‌ی دسترسی‌ها را دارند. اگر Featureها یا نگاشت Endpointها را دقیق‌تر از «یک Feature برای هر Controller» می‌خواهید، پیش از راه‌اندازی اولیه `IIdentityPermissionCatalogContributor` پیاده‌سازی کنید. Access اعلام‌شده در آن بر Endpoint کشف‌شده با همان Method و Route مقدم است. Featureها و Accessهای بعدی (مثلاً Endpointهای نسخه‌های بعد) را با APIهای مدیریت `/identity/features` و `/identity/accesses` ثبت کنید.

<!--#endif -->
## ساختار

| پروژه | لایه | محتوا |
|---|---|---|
| `src/01.Core/PoshtehStarter.Core.Domain` | دامنه | Aggregate `Order`، Invariantها، Domain Eventها |
| `src/01.Core/PoshtehStarter.Core.Contract` | قراردادها | `IOrderCommandRepository`، `IOrderQueryRepository`، DTOها، `PagedResult<T>` |
| `src/01.Core/PoshtehStarter.Core.ApplicationService` | Use Caseها | Command/Queryها و Handlerها، `OrderErrors` |
| `src/02.Infra/PoshtehStarter.Infra.Data.Sql.Command` | سمت نوشتن | `OrderingDbContext`، پیکربندی EF، `OrderCommandRepository` |
| `src/02.Infra/PoshtehStarter.Infra.Data.Sql.Query` | سمت خواندن | `OrderingQueryDbContext` (No-Tracking)، Read Modelها، `OrderQueryRepository` (فیلتر و صفحه‌بندی) |
<!--#if (ModularMonolith) -->
| `src/03.Endpoints/PoshtehStarter.Endpoint.Api` | API | `OrdersController` (Library) |
| `src/04.Host/PoshtehStarter.Host.Web` | Host | `Program.cs`، Swagger، تنظیمات (SQL Server) |
<!--#else -->
| `src/03.Endpoints/PoshtehStarter.Endpoint.Api` | API و Host | `OrdersController`، `Program.cs`، Swagger، تنظیمات (SQL Server) |
<!--#endif -->
| `tests/UnitTests/PoshtehStarter.Core.Domain.Tests` | تست | تست‌های واحد دامنه (xUnit) |

نسخه‌ی پکیج‌ها به‌صورت مرکزی در [Directory.Packages.props](Directory.Packages.props) مدیریت می‌شود. برای ارتقای چارچوب کافی است `PoshtehFrameworkVersion` را تغییر دهید.

## افزودن یک موجودیت جدید

1. **Domain:** Aggregate و Invariantهایش را بنویسید (ارث‌بری از `AggregateRoot`، بازگرداندن `Result`).
2. **Contract:** Repositoryهای نوشتن و خواندن، DTOها و معیار جست‌وجو را تعریف کنید.
3. **ApplicationService:** Commandها، Queryها و Handlerها را اضافه کنید. Handlerها خودکار ثبت می‌شوند.
   - Commit را `TransactionBehavior` انجام می‌دهد. فقط Create که شناسه‌ی تولیدشده را لازم دارد، خودش `CommitAsync` را صدا می‌زند.
4. **Infra:**
   - سمت نوشتن: پیکربندی EF و Repository مشتق از `CommandRepository<T>`.
   - سمت خواندن: Read Model، نگاشت در `OrderingQueryDbContext` و Repository خواندن.
5. **Endpoint:** یک Controller مشتق از `BaseController` بسازید و Repositoryها را در `Program.cs` ثبت کنید.

برنامه در Startup، Migrationهای دیتابیس اپلیکیشن را با `Database.Migrate()` اعمال می‌کند. برای PostgreSQL، در `Program.cs` به‌جای `AddSqlServerCommandPersistence` و `AddSqlServerQueryPersistence` از `AddPostgres…` استفاده کنید، پوشه‌ی `Migrations` را حذف و Migration را با فرمان زیر دوباره بسازید؛ Migration موجود مخصوص SQL Server است.

برای ساخت و اعمال Migration جدید در حالت عادی قالب:

```bash
dotnet ef migrations add MyChange --project src/02.Infra/PoshtehStarter.Infra.Data.Sql.Command --startup-project src/03.Endpoints/PoshtehStarter.Endpoint.Api --context OrderingDbContext --output-dir Migrations
dotnet ef database update --project src/02.Infra/PoshtehStarter.Infra.Data.Sql.Command --startup-project src/03.Endpoints/PoshtehStarter.Endpoint.Api --context OrderingDbContext
```

در حالت `--ModularMonolith true`، مقدار `--startup-project` را به `src/04.Host/PoshtehStarter.Host.Web` تغییر دهید. این فرمان‌ها برای Development هستند؛ اعمال Migration در Production باید در فرایند استقرار کنترل شود.
