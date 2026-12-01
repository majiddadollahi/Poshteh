# پوشته (Poshteh)

**پوشته** یک چارچوب (Framework) سبک برای ساخت سرویس‌های .NET بر پایه‌ی **DDD**، **CQRS** و **معماری لایه‌ای / Clean Architecture** است. هدف آن فراهم کردن اسکلتی یکدست برای مدل دامنه‌ی غنی، Command/Query Dispatcher با Pipeline Behavior، Unit of Work با **Transactional Outbox**، نگاشت یکسان `Result` به پاسخ HTTP و بومی‌سازی پیام‌های خطا است؛ بدون وابستگی به کتابخانه‌هایی مثل MediatR.

| مشخصه | مقدار |
|---|---|
| نسخه‌ی در حال توسعه | `10.1.0` (آخرین نسخه‌ی منتشرشده: `10.0.3`؛ تغییرات در [یادداشت انتشار 10.1.0](docs/RELEASE_NOTES-10.1.md)) |
| Target Framework | `net10.0` |
| SDK | `10.0.302` (طبق [global.json](Framework/global.json)) |
| ORM | Entity Framework Core 10 (SQL Server، PostgreSQL، و هر Provider رابطه‌ای دیگر) |
| مدیریت پکیج | Central Package Management ([Directory.Packages.props](Framework/Directory.Packages.props)) |

---

## فهرست

- [ویژگی‌ها](#ویژگیها)
- [ساختار مخزن](#ساختار-مخزن)
- [معماری و جهت وابستگی‌ها](#معماری-و-جهت-وابستگیها)
- [شروع سریع](#شروع-سریع)
- [ساخت اپلیکیشن جدید با قالب](#ساخت-اپلیکیشن-جدید-با-قالب)
- [راهنمای استفاده](#راهنمای-استفاده)
- [ماژول Identities](#ماژول-identities)
- [جریان یک Command](#جریان-یک-command)
- [ساخت، تست و بسته‌بندی](#ساخت-تست-و-بستهبندی)
- [مستندات](#مستندات)
- [وضعیت فعلی پروژه](#وضعیت-فعلی-پروژه)

---

## ویژگی‌ها

- **مدل دامنه‌ی غنی** — `AggregateRoot`، `BaseEntity`، `ValueObject`، `Enumeration`، `StronglyTypedId<T>`، `Specification<T>` و `DomainEvent`.
- **الگوی Result** — `Result` / `Result<T>` و `Error` با کد پایدار، به‌جای پرتاب Exception برای خطاهای کسب‌وکاری.
- **CQRS بدون وابستگی خارجی** — `ICommandDispatcher` و `IQueryDispatcher` با ثبت خودکار Handlerها از طریق Assembly Scanning.
- **Pipeline Behaviorها** — Logging، Validation، Exception Handling و Transaction به‌صورت پیش‌فرض؛ قابل گسترش با Behaviorهای سفارشی.
- **Unit of Work + Transactional Outbox** — رویدادهای دامنه در همان تراکنش تغییر Aggregate در جدول Outbox ذخیره می‌شوند (همراه با `TraceId`/`SpanId`). پردازشگر پس‌زمینه‌ی اختیاری (`AddOutboxProcessor`) آن‌ها را با تحویل «حداقل یک بار»، Retry با Backoff، Dead-letter، Lease برای اجرای چندنمونه‌ای و پاک‌سازی دوره‌ای به `IOutboxEventHandler<T>`ها می‌رساند.
- **Domain Event Bus درون‌پردازشی** — پس از Commit موفق، رویدادها به `IDomainEventHandler<T>`ها ارسال می‌شوند (Best-effort؛ خطای Handler تراکنش را برنمی‌گرداند).
- **جداسازی سمت نوشتن و خواندن** — `BaseCommandDbContext` / `CommandRepository<T>` در برابر `BaseQueryDbContext` / `ReadRepository<T>` (بدون Tracking).
- **لایه‌ی HTTP یکدست** — تبدیل `Result` به `ProblemDetails` با نگاشت واحد `ErrorType`، `GlobalExceptionHandler` و `BaseController`؛ قالب پیشنهادی برای endpointهای جدید.
- **بومی‌سازی پیام‌ها** — مبتنی بر فایل‌های `.resx` با تفکیک مالکیت کلیدها بر اساس پیشوند (مثلاً `Order.`) و اعتبارسنجی پیکربندی در زمان راه‌اندازی؛ یا (از `10.0.3`) مبتنی بر فایل‌های **JSON** (`Localization/fa.json`) با تشخیص زبان از `Accept-Language`.
- **پاسخ سازگار `ApiResponse`** — `BaseApiController` با شکل ثابت `{ success, message, code, errors, data }` و همان نگاشت `ErrorType`؛ مناسب APIهای قدیمی یا قراردادهای کلاینتی موجود.
- **Audit و Concurrency خودکار** — پرکردن `CreatedBy`/`UpdateDate` با `IClock`/`ICurrentUser` و توکن هم‌زمانی `RowVersion` روی همه‌ی Aggregateها (تعارض ← `409`).
- **ماژول Identities** — مدیریت کاربر، نقش، Feature و Access روی ASP.NET Core Identity به‌صورت ماژول درون‌پردازشی با یک خط `AddPoshtehIdentities`؛ بدون Login/Token و بسته به‌صورت پیش‌فرض.
- **تقویم شمسی** — `Poshteh.Core.Calendar` برای نمایش تاریخ‌ها به شمسی (به وقت ایران)، بدون وابستگی.
- **ابزارهای مشترک** — `IClock`، `ICurrentUser` و `ICorrelationContextAccessor` در `Shared.Kernel`.

---

## ساختار مخزن

```text
Poshteh/
├── .github/workflows/              # ci.yml (Build و تست در هر Push/PR) و publish-nuget.yml (انتشار با Tag)
├── docs/                           # مستندات Identities، Outbox، یادداشت انتشار و تسک‌های بازبینی
├── Framework/                      # کد اصلی چارچوب
│   ├── Poshteh.slnx                # Solution
│   ├── Directory.Build.props       # تنظیمات مشترک Build و نسخه‌گذاری پکیج
│   ├── Directory.Packages.props    # نسخه‌ی مرکزی پکیج‌های NuGet
│   ├── src/
│   │   ├── 00.Shared/   Poshteh.Shared.Kernel
│   │   ├── 01.Core/     Poshteh.Core.Domain
│   │   │                Poshteh.Core.Contract
│   │   │                Poshteh.Core.ApplicationService
│   │   │                Poshteh.Core.Calendar
│   │   │                Poshteh.Core.ModuleKernel   (بدون کد؛ منتشر نمی‌شود)
│   │   ├── 02.Infra/    Poshteh.Infra.Data.Sql.Command
│   │   │                Poshteh.Infra.Data.Sql.Query
│   │   ├── 03.Endpoints/Poshteh.Endpoint.Api
│   │   ├── 04.Host/     Poshteh.Host.Web
│   │   ├── 05.Quality/  Poshteh.Testing.Kit         (بدون کد؛ منتشر نمی‌شود)
│   │   └── 06.Modules/  Poshteh.Identities
│   │                    Poshteh.Identities.Contracts
│   ├── samples/
│   │   └── Poshteh.Sample.Ordering # نمونه‌ی کامل سفارش (Minimal API + SQLite + Outbox)
│   ├── tests/                      # UnitTests، IntegrationTests، ArchitectureTests، ContractTests، Shared
│   ├── benchmarks/                 # BenchmarkDotNet برای Dispatcher
│   ├── templates/
│   │   └── Poshteh.Templates       # قالب dotnet new poshteh
    └── tools/                      # Poshteh.Identities.Design و Test-TemplateMatrix.sh
```

### پکیج‌ها

| پروژه | مسئولیت |
|---|---|
| `Poshteh.Shared.Kernel` | ابزارهای بدون وابستگی: `IClock`، `ICurrentUser`، `CorrelationContext` |
| `Poshteh.Core.Domain` | هسته‌ی مدل دامنه: `AggregateRoot`، `BaseEntity`، `ValueObject`، `Result`/`Error`، `IUnitOfWork`، `Specification` |
| `Poshteh.Core.Contract` | پورت‌ها: `ICommandRepository<T>`، `IReadRepository<T>`، `IDomainEventDispatcher`، `IMessageLocalizer`، Outbox |
| `Poshteh.Core.ApplicationService` | Dispatcherها، Pipeline Behaviorها، Event Bus درون‌پردازشی، `ValidationException`، بومی‌سازی (resx و JSON) |
| `Poshteh.Core.Calendar` | نمایش تاریخ شمسی: `JalaliCalendarService`، `JalaliDisplayFields` (بدون وابستگی) |
| `Poshteh.Core.ModuleKernel` | قرارداد ثبت ماژول‌ها (در دست طراحی؛ تا داشتن کد پکیج منتشر نمی‌شود) |
| `Poshteh.Infra.Data.Sql.Command` | آداپتور EF Core سمت نوشتن: `BaseCommandDbContext`، `CommandRepository<T>`، `UnitOfWork`، Outbox |
| `Poshteh.Infra.Data.Sql.Query` | آداپتور EF Core سمت خواندن: `BaseQueryDbContext`، `ReadRepository<T>` |
| `Poshteh.Endpoint.Api` | نگاشت `Result` به HTTP، `GlobalExceptionHandler`، `BaseController`، `BaseApiController`/`ApiResponse`، Request Localization و Request Culture |
| `Poshteh.Host.Web` | Composition Root نمونه برای وب (منتشر نمی‌شود) |
| `Poshteh.Testing.Kit` | پایه‌ی Contract Test و پیاده‌سازی‌های In-memory (در دست طراحی؛ تا داشتن کد پکیج منتشر نمی‌شود) |
| `Poshteh.Identities` | ماژول مدیریت کاربر، نقش، Feature و Access (EF Core + SQL Server، ASP.NET Core Identity) |
| `Poshteh.Identities.Contracts` | قراردادهای خواندن کاربر و مجوز برای ماژول‌های دیگر؛ بدون EF Core و ASP.NET Identity |
| `Poshteh.Templates` | قالب `dotnet new poshteh` |

---

## معماری و جهت وابستگی‌ها

وابستگی‌ها همیشه **به سمت داخل** (به سوی Domain) هستند. Core هیچ اطلاعی از EF Core یا ASP.NET Core ندارد و تنها از طریق پورت‌های `Core.Contract` با Infra ارتباط می‌گیرد.

```mermaid
flowchart TD
    Host["04.Host<br/>Host.Web"] --> Api["03.Endpoints<br/>Endpoint.Api"]
    Host --> App
    Api --> App["01.Core<br/>ApplicationService"]
    Api --> Domain
    App --> Contract["01.Core<br/>Contract"]
    App --> Domain["01.Core<br/>Domain"]
    App --> Shared["00.Shared<br/>Shared.Kernel"]
    Contract --> Domain
    InfraC["02.Infra<br/>Data.Sql.Command"] --> Contract
    InfraC --> Domain
    InfraQ["02.Infra<br/>Data.Sql.Query"] --> Contract
    Module["06.Modules<br/>Identities"] --> Api
    Module --> InfraC
    Module --> ModContracts["06.Modules<br/>Identities.Contracts"]
    ModContracts --> Contract
```

ماژول‌ها (`06.Modules`) لایه‌های خودشان را داخل یک پکیج دارند و بقیه‌ی برنامه فقط به پکیج `*.Contracts` آن‌ها وابسته می‌شود.

---

## شروع سریع

### پیش‌نیازها

- [.NET SDK 10.0.302](https://dotnet.microsoft.com/download) یا نسخه‌ی Patch بالاتر
- (اختیاری) SQL Server یا PostgreSQL — نمونه‌ی موجود با SQLite اجرا می‌شود و به پایگاه‌داده‌ی جداگانه نیاز ندارد.

### اجرای نمونه‌ی Ordering

```bash
cd Framework
dotnet build Poshteh.slnx
dotnet run --project samples/Poshteh.Sample.Ordering
```

سپس با فایل [Poshteh.Sample.Ordering.http](Framework/samples/Poshteh.Sample.Ordering/Poshteh.Sample.Ordering.http) یا `curl` درخواست بفرستید:

```bash
curl -X POST http://localhost:5080/orders \
  -H "Content-Type: application/json" \
  -d '{
        "customerName": "Ada Lovelace",
        "items": [
          { "productName": "Mechanical Keyboard", "unitPrice": 120.50, "quantity": 1 },
          { "productName": "USB-C Hub",          "unitPrice": 35.00,  "quantity": 2 }
        ]
      }'

curl http://localhost:5080/orders/1
```

نمونه در شروع، Migrationهای SQLite را اعمال می‌کند. پس از ثبت سفارش دو لاگ می‌بینید:
- `OrderCreatedEventHandler` بلافاصله پس از Commit (مسیر درون‌پردازشی: Commit → Domain Event Dispatcher → Event Bus → Handler).
- `OrderCreatedOutboxHandler` چند ثانیه بعد، وقتی پردازشگر Outbox ردیف ذخیره‌شده را تحویل می‌دهد.

---

## ساخت اپلیکیشن جدید با قالب

با قالب `poshteh` می‌توانید یک Solution لایه‌ای کامل بسازید که به پکیج‌های `Poshteh.*` ارجاع می‌دهد. این Solution یک Web API مستقل و قابل اجرا است که این‌ها را دارد:
- SQL Server به‌صورت پیش‌فرض: LocalDB با Windows Authentication و دیتابیس `<نام برنامه>DB`
- لایه‌های Domain، Contract، ApplicationService و Infra (سمت نوشتن و خواندن)
- Controllerها و Swagger
- نمونه‌ی کامل CRUD با فیلتر و صفحه‌بندی
- تست‌های واحد

با `--ModularMonolith` راه‌اندازی برنامه به پروژه‌ی جدای Host.Web منتقل می‌شود:

با `--with-identities` ماژول Identities هم اضافه و پیکربندی می‌شود (SQL Server):

```powershell
dotnet new install Poshteh.Templates
dotnet new poshteh -n Mahtab                    # Endpoint.Api خودش اجرا می‌شود
dotnet new poshteh -n Shop --ModularMonolith    # Host.Web جدا
dotnet new poshteh -n Portal --with-identities  # همراه با ماژول Identities
```

جزئیات پارامترها، بسته‌بندی و نگهداری قالب در [Poshteh.Templates/README.md](Framework/templates/Poshteh.Templates/README.md) آمده است.

---

## راهنمای استفاده

مثال‌های زیر از نمونه‌ی [Poshteh.Sample.Ordering](Framework/samples/Poshteh.Sample.Ordering/) گرفته شده‌اند.

### ۱. تعریف Aggregate

Invariantها داخل Aggregate بررسی می‌شوند و خطا به‌شکل `Result.Failure` برمی‌گردد:

```csharp
public sealed class Order : AggregateRoot
{
    private readonly List<OrderItem> _items = [];

    public string CustomerName { get; private set; } = string.Empty;
    public IReadOnlyList<OrderItem> Items => _items;

    public static Result<Order> Create(string customerName, IReadOnlyCollection<(string, decimal, int)> items)
    {
        if (string.IsNullOrWhiteSpace(customerName))
            return Result.Failure<Order>(new Error("Order.CustomerNameRequired"));

        var order = new Order(customerName.Trim());
        // ... افزودن اقلام
        order.AddDomainEvent(new OrderCreatedEvent(order.CustomerName, order._items.Count, order.TotalAmount));
        return order;
    }
}
```

### ۲. Command و Handler

```csharp
public sealed record CreateOrderCommand(string CustomerName, IReadOnlyCollection<CreateOrderItem> Items)
    : ICommand<long>;

public sealed class CreateOrderCommandHandler(ICommandRepository<Order> orders)
    : ICommandHandler<CreateOrderCommand, long>
{
    public async Task<Result<long>> Handle(CreateOrderCommand command, CancellationToken ct = default)
    {
        var orderResult = Order.Create(command.CustomerName, /* items */);
        if (orderResult.IsFailure)
            return Result.Failure<long>(orderResult.Error);

        await orders.AddAsync(orderResult.Value, ct);
        return orderResult.Value.Id;
    }
}
```

> `TransactionBehavior` پس از موفقیت هر `ICommand`، اگر `IUnitOfWork` ثبت شده باشد، `CommitAsync` را خودش صدا می‌زند. در نتیجه‌ی ناموفق یا Exception نیز `RollbackAsync` اجرا می‌شود؛ پیاده‌سازی EF Core با پاک‌کردن Change Tracker مانع ذخیره‌شدن ناخواسته‌ی تغییرات Command شکست‌خورده در همان Scope می‌شود.

`AddSqlCommandPersistence` یک interceptor برای Audit و optimistic concurrency ثبت می‌کند. زمان از `IClock` و شناسه‌ی عامل از `ICurrentUser` خوانده می‌شود؛ اگر Host پیاده‌سازی اختصاصی ثبت نکند مقدار Audit برابر `system` است:

```csharp
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddSqlCommandPersistence<OrderingDbContext>(options => options.UseSqlite(connectionString));
```

`AggregateRoot.RowVersion` در SQL Server به rowversion بومی و در SQLite/PostgreSQL به توکن مدیریت‌شده توسط برنامه نگاشت می‌شود. تعارض به `Error.ConcurrencyConflict` و پاسخ HTTP `409` تبدیل می‌شود.

### ۳. Query

```csharp
public sealed record GetOrderByIdQuery(long OrderId) : IQuery<OrderDto>;

public sealed class GetOrderByIdQueryHandler(IReadRepository<OrderReadModel> orders)
    : IQueryHandler<GetOrderByIdQuery, OrderDto>
{
    public async Task<Result<OrderDto>> Handle(GetOrderByIdQuery query, CancellationToken ct = default)
    {
        var order = await orders.GetByIdAsync(query.OrderId, ct);
        return order is null
            ? Result.Failure<OrderDto>(new Error("Order.NotFound"))
            : new OrderDto(/* ... */);
    }
}
```

برای فهرست عمومی از overload صفحه‌بندی‌شده‌ی `ListAsync(skip, take)` استفاده کنید؛ مقدار پیش‌فرض ۱۰۰ و سقف `take` برابر ۵۰۰ است. overload قدیمی بدون صفحه‌بندی منسوخ شده و حداکثر ۱۰۰ ردیف برمی‌گرداند.

### ۴. Domain Event Handler

```csharp
public sealed class OrderCreatedEventHandler(ILogger<OrderCreatedEventHandler> logger)
    : IDomainEventHandler<OrderCreatedEvent>
{
    public Task HandleAsync(OrderCreatedEvent @event, CancellationToken ct = default)
    {
        logger.LogInformation("Order created for {CustomerName}", @event.CustomerName);
        return Task.CompletedTask;
    }
}
```

`IDomainEventHandler<T>` درون‌پردازشی و Best-effort است: بلافاصله پس از Commit اجرا می‌شود و اگر Process پیش از آن متوقف شود یا Handler خطا بدهد، دوباره اجرا نمی‌شود. برای واکنش‌هایی که نباید گم شوند (ارسال ایمیل، فراخوانی سرویس دیگر، انتشار در Message Broker) از **Outbox** استفاده کنید:

```csharp
[DomainEventName("Ordering.OrderCreated")]   // نام پایدار ذخیره‌شده؛ بدون آن FullName نوع
public sealed class OrderCreatedEvent(...) : DomainEvent { ... }

public sealed class NotifyWarehouse(IWarehouseClient warehouse) : IOutboxEventHandler<OrderCreatedEvent>
{
    public Task HandleAsync(OrderCreatedEvent @event, OutboxEventContext context, CancellationToken ct = default) =>
        warehouse.ReserveAsync(@event.OrderId, idempotencyKey: context.EventId, ct);   // EventId = کلید Idempotency
}

builder.Services.AddOutboxProcessor(options => options.AddEventsFrom(typeof(Order).Assembly));
```

- هر رویداد به هر **نوع** Handler یک بار می‌رسد: `IDomainEventHandler<T>` از مسیر درون‌پردازشی و `IOutboxEventHandler<T>` از پردازشگر. برای یک واکنش فقط یکی را پیاده‌سازی کنید تا تکراری اجرا نشود.
- تحویل Outbox «حداقل یک بار» است: توقف Process بین اجرای Handler و ثبت نتیجه، پایان Lease یا Retry پس از خطای Handler دیگرِ همان رویداد، رویداد را دوباره تحویل می‌دهد. Handlerها را با `context.EventId` Idempotent کنید.
- نوع رویداد با **نام منطقی** و فقط از فهرست مجاز (`AddEventsFrom` / `AddEvent<T>` و نوع رویداد Handlerهای ثبت‌شده) شناسایی می‌شود و هرگز با `Type.GetType` بارگذاری نمی‌شود. نام ناشناخته یا Payload خراب مستقیم Dead-letter می‌شود.
- پردازشگر را در Host وب یا در یک Worker جدا اجرا کنید؛ چند نمونه‌ی هم‌زمان مجاز است. تنظیمات `OutboxOptions`: `BatchSize` (۵۰)، `PollingInterval` (۵ ثانیه)، `LeaseDuration` (۵ دقیقه؛ باید از زمان یک Batch بیشتر باشد)، `MaxAttempts` (۱۰)، `BaseRetryDelay`/`MaxRetryDelay` (۱۰ ثانیه تا ۳۰ دقیقه، دوبرابرشونده)، `RetentionPeriod` (۷ روز؛ ردیف‌های Dead-letter حذف نمی‌شوند)، `CleanupInterval` (۱ ساعت).
- Payload رویداد به‌صورت متن ساده (JSON) ذخیره می‌شود؛ اطلاعات شخصی یا محرمانه را در رویداد نگذارید و فقط شناسه‌ها را بفرستید.

### ۵. Persistence

```csharp
public sealed class OrderingDbContext(DbContextOptions<OrderingDbContext> options)
    : BaseCommandDbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder); // جدول Outbox را پیکربندی می‌کند (ارتقا: docs/outbox/Outbox-Upgrade.md)
        modelBuilder.ApplyConfiguration(new OrderConfiguration());
    }
}

// CommandRepository<T> انتزاعی است؛ هر Aggregate مخزن مخصوص خودش را دارد.
public sealed class OrderCommandRepository(BaseCommandDbContext dbContext)
    : CommandRepository<Order>(dbContext);
```

### ۶. Composition Root (`Program.cs`)

```csharp
var builder = WebApplication.CreateBuilder(args);

// سمت نوشتن — یکی از این سه:
builder.Services.AddSqlCommandPersistence<OrderingDbContext>(o => o.UseSqlite(connectionString));
// builder.Services.AddSqlServerCommandPersistence<OrderingDbContext>(connectionString);
// builder.Services.AddPostgresCommandPersistence<OrderingDbContext>(connectionString);

// سمت خواندن (اختیاری):
// builder.Services.AddSqlServerQueryPersistence<OrderingQueryDbContext>(connectionString);

builder.Services.AddScoped<ICommandRepository<Order>, OrderCommandRepository>();

// Dispatcherها، Behaviorها، Event Bus و اسکن Handlerها
builder.Services.AddApplicationService(typeof(CreateOrderCommandHandler).Assembly);

// Controllerها، ProblemDetails، GlobalExceptionHandler و بومی‌سازی
builder.Services.AddEndpointApi();

var app = builder.Build();
app.UseExceptionHandler();

app.MapGet("/orders/{id:long}", async (long id, IQueryDispatcher dispatcher, IMessageLocalizer localizer, CancellationToken ct) =>
    (await dispatcher.Send(new GetOrderByIdQuery(id), ct)).ToApiResult(localizer));

app.Run();
```

اگر از Controller استفاده می‌کنید، از `BaseController` ارث ببرید و `ExecuteCreate` / `ExecuteUpdate` / `ExecuteDelete` / `ExecuteQuery` را صدا بزنید. در این حالت `app.MapControllers()` را هم اضافه کنید.

### ۷. بومی‌سازی پیام‌های خطا

```csharp
builder.Services.AddPoshtehLocalization(options =>
{
    options.DefaultCultureName = "fa-IR";
    options.SupportedCultureNames.Add("fa-IR");
    options.SupportedCultureNames.Add("en-US");
});

// کلیدهایی که با "Order." شروع می‌شوند فقط در OrderMessages.resx جست‌وجو می‌شوند.
builder.Services.AddPoshtehMessageResources<OrderMessages>("Order.");

// ...
app.UsePoshtehRequestLocalization(); // پیکربندی را هنگام شروع برنامه اعتبارسنجی می‌کند
```

- ثبت دو Provider با پیشوند یکسان، یا نبودن Manifest منبع، **در زمان راه‌اندازی** خطا می‌دهد، نه در اولین درخواست.
- متن داخلی Exceptionها هرگز به کلاینت برگردانده نمی‌شود. خطاهای پیش‌بینی‌نشده به کلید امن `Common.UnexpectedError` نگاشت می‌شوند.

### نگاشت نوع خطا به وضعیت HTTP

هر `Error` یک `ErrorType` دارد. `ToApiResult` و `BaseApiController` هر دو از یک نگاشت مرکزی استفاده می‌کنند؛ بنابراین شکل پاسخ می‌تواند متفاوت باشد، اما وضعیت HTTP یکسان است. برای endpointهای جدید، `BaseController` و قالب استاندارد `ProblemDetails` (با فیلد `code`) پیشنهاد می‌شود. `BaseApiController`/`ApiResponse` برای قراردادهای موجود پشتیبانی می‌شود.

برای کدهای قدیمی که نوع صریح ندارند، نوع به‌صورت سازگار و بدون حساسیت به حروف از `Error.Code` استنتاج می‌شود. خطاهای جدید بهتر است نوع را صریح اعلام کنند:

```csharp
new Error("Order.NotFound", ErrorType.NotFound);
new Error("Common.UnexpectedError", ErrorType.Unexpected);
```

| `ErrorType` | وضعیت HTTP |
|---|---|
| — (موفق، `Result<T>`) | `200 OK` |
| — (موفق، `Result`) | `204 No Content` |
| `Validation` | `422 Unprocessable Entity` |
| `NotFound` | `404 Not Found` |
| `Conflict` | `409 Conflict` |
| `Unauthorized` | `401 Unauthorized` |
| `Forbidden` | `403 Forbidden` |
| `Failure` | `400 Bad Request` |
| `Unexpected` | `500 Internal Server Error` |

`DomainException` یک `Failure` امن با وضعیت 400 است. Exception پیش‌بینی‌نشده به `Unexpected` و وضعیت 500 تبدیل می‌شود. لغو درخواست کاربر (`OperationCanceledException` با توکن لغوشده) دوباره پرتاب می‌شود و پاسخ خطای مصنوعی یا لاگ Error تولید نمی‌کند.

### ۸. بومی‌سازی با فایل‌های JSON

جایگزینی برای `.resx`: پیام‌ها در فایل‌های تخت `code → message` نگهداری می‌شوند.

```jsonc
// Localization/fa.json  (کامنت و ویرگول انتهایی مجاز است؛ کلیدها حساس به حروف کوچک/بزرگ‌اند)
{
  "Common.Saved": "ذخیره شد",
  "Order.NotFound": "سفارش {0} یافت نشد",
  "Identity.PasswordInvalid": "رمز عبور نامعتبر است: {0}",
  "Identity.PasswordTooShort": "رمز عبور کوتاه است",
}
```

```jsonc
// appsettings.json — همه‌ی مقادیر اختیاری‌اند (این‌ها پیش‌فرض‌ها هستند)
"Localization": {
  "ResourcesPath": "Localization",       // نسبت به ContentRootPath یا مسیر مطلق
  "DefaultCulture": "fa",
  "SupportedCultures": [ "fa", "en" ]    // فایل هر کدام باید وجود داشته باشد
}
```

```csharp
builder.Services.AddEndpointApi();
builder.Services.AddPoshtehJsonLocalization(builder.Configuration, builder.Environment);
builder.Services.AddControllers(o => o.Filters.Add<LocalizationValidationExceptionFilter>());

var app = builder.Build();
app.UsePoshtehRequestCulture();   // پیش از هر چیزی که پیام بومی‌سازی می‌کند
```

- `AddPoshtehJsonLocalization` فایل‌ها را **همان لحظه** بارگذاری و اعتبارسنجی می‌کند: نبودن پوشه `DirectoryNotFoundException`، نبودن فایل یکی از `SupportedCultures` خطای `FileNotFoundException` و نبودن `DefaultCulture` خطای `InvalidOperationException` می‌دهد. هر فایل `*.json` دیگری در پوشه هم به‌عنوان یک زبان جدید بارگذاری می‌شود.
- `JsonMessageLocalizer` هم `IJsonMessageLocalizer` است و هم جایگزین `IMessageLocalizer` می‌شود، پس `ToApiResult` و `GlobalExceptionHandler` هم از همین فایل‌ها می‌خوانند.
- Middleware زبان را یک بار در هر درخواست از `Accept-Language` (به ترتیب سرآیند و بدون توجه به `q`) تعیین می‌کند، در `HttpContext.Items["Poshteh.RequestCulture"]` قرار می‌دهد و `CultureInfo.CurrentCulture/CurrentUICulture` را تنظیم می‌کند. `fa-IR` به `fa` نرمال می‌شود.
- ترتیب جست‌وجو: زبان درخواست ← `DefaultCulture` ← هر زبانی که کلید را دارد.
- در Worker یا Job پس‌زمینه از `AddPoshtehJsonLocalizationCore(configuration, environment)` (در `Poshteh.Core.ApplicationService`) و `GetForCulture` استفاده کنید؛ در این حالت زبان پیش‌فرض همیشه `DefaultCulture` است.

متدهای `IJsonMessageLocalizer`:

| متد | رفتار |
|---|---|
| `Get(code)` | ترجمه در زبان درخواست؛ کد خالی ← `""`؛ نبودن ترجمه ← خود کد |
| `Get(code, args)` | `string.Format(InvariantCulture, …)`؛ نبودن ترجمه ← `code\|arg1\|arg2`؛ قالب نامعتبر ← متن خام |
| `Get(Error)` | اگر **همه‌ی** آرگومان‌ها رشته باشند، هر کدام به‌عنوان کد پیام ترجمه (یا همان‌طور نگه داشته) و با `"؛ "` (فارسی) یا `"; "` در یک `{0}` قرار می‌گیرند |
| `GetForCulture(culture, code, args)` | مانند `Get` با زبان صریح |

برای خطایی که فقط آرگومان دارد از `Error.WithArgs("Identity.PasswordInvalid", "Identity.PasswordTooShort")` استفاده کنید؛ `new Error(code, arg)` آرگومان را در `Message` می‌گذارد.

### ۹. `BaseApiController` و `ApiResponse`

`BaseApiController` (جدا از `BaseController` و بدون نیاز به Dispatcher) همه‌ی پاسخ‌ها را در قالب زیر برمی‌گرداند. Localizer از `HttpContext.RequestServices` گرفته می‌شود، پس Constructor کنترلر شما آزاد است.

```json
{ "success": false, "message": "سفارش 7 یافت نشد", "code": "Order.NotFound",
  "errors": [ { "code": "Order.NotFound", "message": "سفارش 7 یافت نشد" } ], "data": null }
```

```csharp
public sealed class OrdersController(IOrderService orders) : BaseApiController
{
    [HttpGet("{id}")]
    public async Task<IActionResult> Get(long id) => HandleResult(await orders.GetAsync(id));

    [HttpPost]
    public async Task<IActionResult> Create(CreateOrder input) => HandleResult(await orders.CreateAsync(input), "Common.Saved");
}
```

`HandleResult`، `OkResponse`، `FailResponse` و `FailFromError` در دسترس‌اند. وضعیت HTTP از همان نگاشت مرکزی `ErrorType` در جدول بالا تعیین می‌شود؛ نوع پاسخ (`ApiResponse` در برابر `ProblemDetails`) دیگر باعث تفاوت status code نمی‌شود.

### ۱۰. `ValidationException`

```csharp
var errors = new List<ValidationError>();
if (string.IsNullOrWhiteSpace(input.Title)) errors.Add(new("Title", "Work.Task.TitleRequired"));
errors.ThrowIfIsInvalid();
```

`ErrorMessage` یک **کد پیام** است. `LocalizationValidationExceptionFilter` آن را به پاسخ `400` با `ApiResponse` تبدیل می‌کند (کد خالی ← `Validation.Failed`؛ `code`/`message` سطح بالا از اولین خطا). `ExceptionHandlingBehavior` این Exception را نمی‌بلعد و دوباره پرتاب می‌کند تا به فیلتر برسد. این ابزار از `IValidator<T>`/`ValidationBehavior` (که `Result` برمی‌گرداند) جداست.

### ۱۱. تقویم شمسی (`Poshteh.Core.Calendar`)

فقط برای نمایش؛ ذخیره‌سازی و منطق همچنان میلادی/UTC است.

```csharp
JalaliCalendarService.FormatDate(new DateOnly(2024, 3, 20));                    // "1403/01/01" (بدون تبدیل منطقه‌ی زمانی)
JalaliCalendarService.FormatDateTime(new DateTime(2025, 1, 15, 21, 0, 0, DateTimeKind.Utc)); // "1403/10/27 00:30"
JalaliCalendarService.FormatDateTimeWithSeconds(createdAtUtc);                  // "yyyy/MM/dd HH:mm:ss"
JalaliDisplayFields.PropertyNameFor("CreatedAt");                              // "CreatedAtJalali"
```

`DateTime` با `Kind=Unspecified` به‌عنوان UTC در نظر گرفته می‌شود و سپس به وقت ایران (`Iran Standard Time` / `Asia/Tehran`، در نبود آن ‎+03:30) تبدیل می‌شود. ورودی `null` خروجی `null` دارد.

---

## ماژول Identities

`Poshteh.Identities` مدیریت کاربر، نقش، Feature و Access را به‌صورت یک ماژول درون‌پردازشی (SQL Server) فراهم می‌کند. Login و صدور Token جزو ماژول نیست؛ احراز هویت با Scheme خود برنامه انجام می‌شود.

```csharp
builder.Services.AddAuthentication(/* Scheme شما، مثلاً JwtBearer */);
builder.Services.AddAuthorization(options =>
    options.AddPolicy("IdentityAdmin", policy => policy.RequireAuthenticatedUser()));

builder.Services.AddPoshtehIdentities(builder.Configuration);   // تنها خط ماژول

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
```

- APIها زیر `/identity` هستند (`Identities:RoutePrefix`). تا Policy مدیریتی تعریف نشود، همه‌ی Endpointها بسته‌اند.
- ماژول Scheme، Cookie یا تنظیمات Auth برنامه را تغییر نمی‌دهد و Unit of Work برنامه را Commit نمی‌کند.
- جلوگیری از ارتقای دسترسی، حفظ آخرین مدیر، Lockout و پاسخ زمان‌ثابت برای کاربر ناشناس پیاده‌سازی و تست شده‌اند. نکات امنیتی سمت Host در بخش 4.1 سند یکپارچه‌سازی است.
- ماژول‌های دیگر فقط `Poshteh.Identities.Contracts` را ارجاع می‌دهند.

جزئیات: [یکپارچه‌سازی](docs/identities/Identities-Integration.md)، [Migrationها](docs/identities/Identities-Migrations.md) و [تست‌ها](docs/identities/Identities-Testing.md).

---

## جریان یک Command

Behaviorها به ترتیب ثبت، از بیرون به داخل اجرا می‌شوند:

```mermaid
sequenceDiagram
    participant E as Endpoint
    participant D as CommandDispatcher
    participant L as LoggingBehavior
    participant V as ValidationBehavior
    participant X as ExceptionHandlingBehavior
    participant T as TransactionBehavior
    participant H as Handler
    participant U as UnitOfWork
    participant B as EventBus

    E->>D: Send(command)
    D->>L: Handle
    L->>V: next()
    V->>V: اجرای IValidator<TRequest>ها
    V->>X: next()
    X->>T: next() (داخل try/catch)
    T->>H: next()
    H-->>T: Result
    T->>U: CommitAsync() (در صورت موفقیت)
    U->>U: SaveChanges + ذخیره‌ی رویدادها در Outbox
    U->>B: ارسال Domain Eventها (Best-effort)
    T-->>E: Result → ToApiResult()
```

برای افزودن اعتبارسنجی، کافی است `IValidator<TCommand>` یا `IAsyncValidator<TCommand>` را پیاده‌سازی کنید. Validatorها و Behaviorهای سفارشی (`IPipelineBehavior<,>`) در Assemblyهای ارسال‌شده به `AddApplicationService` به‌صورت خودکار پیدا و ثبت می‌شوند و نیازی به ثبت دستی ندارند. همه‌ی خطاهای Validatorها اجرا و جمع‌آوری می‌شوند.

---

## ساخت، تست و بسته‌بندی

همه‌ی دستورها از پوشه‌ی `Framework/` اجرا می‌شوند:

```bash
# ساخت
dotnet build Poshteh.slnx

# اجرای تست‌ها
dotnet test Poshteh.slnx

# همراه با گزارش پوشش و آستانه‌ی ۷۰٪ برای پکیج‌های هسته
dotnet test Poshteh.slnx -p:CollectCoverage=true

# تولید پکیج‌های NuGet
dotnet pack Poshteh.slnx -c Release
```

**تست‌ها**
- تست‌های Integration روی SQL Server و PostgreSQL واقعی اجرا می‌شوند. اگر Docker روشن باشد، Testcontainers سرورها را خودکار بالا می‌آورد. در غیر این صورت `POSHTEH_SQL` و `POSHTEH_POSTGRES` را تنظیم کنید؛ بدون هیچ‌کدام، این تست‌ها Skip می‌شوند. جزئیات در [tests/IntegrationTests/README.md](Framework/tests/IntegrationTests/README.md) است.
- فهرست پروژه‌های تست واحد و آستانه‌های پوشش در [tests/UnitTests/README.md](Framework/tests/UnitTests/README.md) است.
- CI (`.github/workflows/ci.yml`) در هر Push و Pull Request همه‌ی تست‌ها را با SQL Server و PostgreSQL اجرا می‌کند. اگر حتی یک تست Skip شود یا پوشش از آستانه کمتر باشد، CI شکست می‌خورد.

**بسته‌بندی**
- فقط پروژه‌هایی که `IsPackable=true` دارند پکیج می‌شوند: ۱۰ پکیج `src/` و `Poshteh.Templates`. `Host.Web`، `ModuleKernel`، `Testing.Kit`، نمونه‌ها، تست‌ها و ابزارها پکیج نمی‌شوند.
- Build پروژه‌های قابل بسته‌بندی، پکیج را هم می‌سازد.
- نسخه از `PoshtehVersion` در `Directory.Build.props` خوانده می‌شود (فعلاً `10.1.0`). برای تغییر موقت: `dotnet pack -p:PoshtehVersion=10.1.1`. نسخه‌ی قالب (`PoshtehFrameworkVersion` و `template.json`) باید با آن یکی باشد؛ Workflow انتشار این را بررسی می‌کند.
- مسیر خروجی پکیج‌ها:
  - در Windows، اگر درایو `D:` وجود داشته باشد: `D:\NuGets`
  - در غیر این صورت: `Framework/artifacts/packages`
  - برای تغییر مسیر: `-p:PoshtehPackageOutputPath=<path>`

**انتشار**: با Push یک Tag مانند `v10.1.0`، Workflow `publish-nuget.yml` نسخه را بررسی، تست‌ها را اجرا و پکیج‌ها را در nuget.org منتشر می‌کند. چک‌لیست پیش از Tag در [Identities-Release.md](docs/identities/Identities-Release.md) است.

---

## مستندات

| سند | موضوع |
|---|---|
| [RELEASE_NOTES-10.1.md](docs/RELEASE_NOTES-10.1.md) | تغییرات رفتاری و جدید نسخه‌ی 10.1.0 |
| [Outbox-Upgrade.md](docs/outbox/Outbox-Upgrade.md) | ارتقای جدول Outbox، Migration و فعال‌کردن پردازشگر |
| [Identities-Integration.md](docs/identities/Identities-Integration.md) | افزودن ماژول Identities به برنامه، تنظیمات و امنیت Host |
| [Identities-Migrations.md](docs/identities/Identities-Migrations.md) | Migrationهای ماژول، Script و Bundle |
| [Identities-ADR.md](docs/identities/Identities-ADR.md) / [Identities-Implementation.md](docs/identities/Identities-Implementation.md) | تصمیم‌های معماری و جزئیات پیاده‌سازی |
| [Identities-Testing.md](docs/identities/Identities-Testing.md) | نتایج تست ماژول و ماتریس قالب |
| [Identities-Release.md](docs/identities/Identities-Release.md) | فهرست پکیج‌ها و چک‌لیست انتشار |
| [Review-Tasks-10.1.md](docs/tasks/Review-Tasks-10.1.md) | تسک‌های بازبینی کد (T1 تا T8) و وضعیت آن‌ها |

---

## وضعیت فعلی پروژه

| بخش | وضعیت |
|---|---|
| Domain، Contract، ApplicationService | ✅ پیاده‌سازی شده |
| Infra (Command / Query) | ✅ پیاده‌سازی شده |
| Endpoint.Api | ✅ پیاده‌سازی شده |
| نمونه‌ی Ordering | ✅ قابل اجرا (SQLite) |
| Unit Test | ✅ `Core.Domain.Tests`، `Core.ApplicationService.Tests` (شامل `Endpoint.Api`)، `Identities.Tests`؛ پوشش خطوط پکیج‌های هسته بالای ۷۰٪ |
| پردازشگر Outbox (`AddOutboxProcessor`) | ✅ پیاده‌سازی شده (SQL Server، PostgreSQL، SQLite و هر Provider رابطه‌ای EF Core)؛ پردازشگر را در Host خودتان (وب یا Worker) ثبت می‌کنید |
| `Core.ModuleKernel` / `Testing.Kit` | ⏳ فقط پروژه‌ی خالی (`IsPackable=false`) |
| Architecture / Contract / Integration Tests | ✅ برای Identities و لایه‌ی داده (`Infra.Data.Sql.Tests` روی SQLite، SQL Server و PostgreSQL)؛ در CI بدون Skip |
| ماژول Identities (`Poshteh.Identities`، `Poshteh.Identities.Contracts`) | ✅ پیاده‌سازی شده (SQL Server) |
| قالب `dotnet new poshteh` (`Poshteh.Templates`) | ✅ پیاده‌سازی شده (با `--ModularMonolith` و `--with-identities`) |
| ابزارهای CLI | ⏳ رزرو شده |
