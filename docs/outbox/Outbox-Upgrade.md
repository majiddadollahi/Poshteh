# ارتقای جدول Outbox (پردازشگر Outbox)

این نسخه پردازشگر Outbox را اضافه می‌کند و شِمای جدول `OutboxEvents` را تغییر می‌دهد. هر برنامه‌ای که از `BaseCommandDbContext` ارث می‌برد، باید یک Migration بسازد؛ حتی اگر پردازشگر را فعال نکند.

## تغییرات جدول

| ستون | تغییر |
|---|---|
| `IsProcessed` | **حذف شد**؛ به‌جای آن `Status` آمده است |
| `Status` (`int`) | جدید: `0` = Pending، `1` = Processed، `2` = DeadLettered |
| `NextAttemptOn` (`datetime2`) | جدید: زودترین زمان تلاش بعدی (Backoff) |
| `LockId` (`uniqueidentifier`, nullable) | جدید: مالک Lease |
| `LockedUntil` (`datetime2`, nullable) | جدید: پایان Lease |
| `LastError` | حداکثر طول ۲۰۰۰ |
| `EventTypeName` | به‌جای `AssemblyQualifiedName`، **نام منطقی** رویداد (`[DomainEventName]` یا `FullName` نوع) |
| `AggregateTypeName` | `FullName` بدون نام Assembly |
| ایندکس‌ها | `(IsProcessed, OccurredOn)` حذف؛ `(Status, NextAttemptOn)` و `(Status, ProcessedOn)` اضافه |

## Migration

```bash
dotnet ef migrations add OutboxProcessor
```

سپس در متد `Up` Migration ساخته‌شده، **بعد از** `AddColumn` ستون‌های `Status` و `NextAttemptOn` این خط را اضافه کنید:

```csharp
// همه‌ی ردیف‌های قبلی پیش‌تر درون‌پردازشی تحویل شده‌اند (پیش از این نسخه پردازشگری نبود) و نام نوعشان
// به قالب قدیم است؛ اگر Pending بمانند، پردازشگر آن‌ها را به‌عنوان «نام ثبت‌نشده» Dead-letter می‌کند.
migrationBuilder.Sql("UPDATE OutboxEvents SET Status = 1, ProcessedOn = COALESCE(ProcessedOn, OccurredOn)");
```

در PostgreSQL نام جدول و ستون‌ها را مطابق قرارداد نام‌گذاری پروژه‌ی خودتان (مثلاً با `"..."`) بنویسید.

برنامه‌هایی که از `EnsureCreated` استفاده می‌کنند (نمونه‌ی Ordering و قالب) باید پایگاه داده‌ی محلی را حذف کنند تا دوباره ساخته شود.

## فعال‌کردن پردازشگر

```csharp
builder.Services.AddSqlCommandPersistence<OrderingDbContext>(...);
builder.Services.AddOutboxProcessor(options => options.AddEventsFrom(typeof(Order).Assembly));
```

- Handlerها `IOutboxEventHandler<TEvent>` را پیاده‌سازی می‌کنند و با `AddApplicationService`/`AddPoshtehHandlersFrom` خودکار ثبت می‌شوند.
- نوع رویدادهای Handlerهای ثبت‌شده خودکار در فهرست مجاز قرار می‌گیرند. `AddEventsFrom` بقیه‌ی رویدادهای دامنه را هم مجاز می‌کند تا رویدادهای بدون Handler به‌جای Dead-letter، `Processed` شوند.
- پیش از اولین انتشار هر رویداد، `[DomainEventName("Module.EventName")]` بگذارید تا تغییر نام یا Namespace نوع، ردیف‌های ذخیره‌شده را بی‌اعتبار نکند.
- رابط غیرجنریک قبلی `IOutboxEventHandler` (که هرگز صدا زده نمی‌شد) `Obsolete` شده است.

## تضمین‌ها و محدودیت‌ها

- **حداقل یک بار.** دو نمونه‌ی هم‌زمان یک ردیف را با هم برنمی‌دارند (UPDATE شرطی روی خود ردیف)، و ردیف پردازش‌شده پس از Restart دوباره تحویل نمی‌شود. ولی این حالت‌ها رویداد را دوباره تحویل می‌دهند: توقف Process پس از Handler و پیش از ثبت نتیجه، طولانی‌تر شدن یک Batch از `LeaseDuration`، و Retry پس از خطای یکی از چند Handler یک رویداد (Handlerهای موفق هم دوباره صدا زده می‌شوند). Handlerها را با `OutboxEventContext.EventId` Idempotent کنید.
- **ترتیب.** ردیف‌ها به ترتیب `OccurredOn` برداشته می‌شوند، ولی با چند نمونه یا Retry ترتیب تضمین نمی‌شود.
- **Dead-letter.** ردیف‌های `Status = 2` حذف نمی‌شوند. علت در `LastError` است؛ برای ارسال دوباره: `UPDATE OutboxEvents SET Status = 0, RetryCount = 0, NextAttemptOn = <now> WHERE EventId = ...`.
- **داده‌ی شخصی.** Payload متن ساده است و ردیف‌های پردازش‌شده تا `RetentionPeriod` (پیش‌فرض ۷ روز) می‌مانند. رویدادها را کوچک و بدون داده‌ی حساس نگه دارید.
- ماژول Identities جدول Outbox ندارد و رویدادهایش همچنان درون‌پردازشی و Best-effort هستند.
