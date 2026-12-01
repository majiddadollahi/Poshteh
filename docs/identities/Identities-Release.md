# انتشار نسخه‌ی 10.1.0

**وضعیت: آماده‌ی انتشار، منتشر نشده.** هیچ Commit، Tag یا اجرای Workflowی انجام نشده است.

## پکیج‌ها

Tag بعدی `v10.1.0` (Workflow `publish-nuget.yml`) این ۱۳ پکیج را می‌فرستد:

| پکیج | توضیح |
|---|---|
| `Poshteh.Identities.Contracts` | **تازه** |
| `Poshteh.Identities` | **تازه** |
| `Poshteh.Core.ApplicationService`، `Poshteh.Core.Contract`، `Poshteh.Endpoint.Api` | تغییرات افزایشی C1 تا C5 |
| `Poshteh.Templates` | پارامتر `--with-identities` |
| بقیه (`Shared.Kernel`، `Core.Domain`، `Core.Calendar`، `Infra.*`) | فقط شماره‌ی نسخه |
| `Core.ModuleKernel`، `Testing.Kit` | منتشر نمی‌شوند (بدون کد؛ `IsPackable=false`، T8) |

نسخه در سه جا یکی است و CI آن را چک می‌کند: `Framework/Directory.Build.props`، `Directory.Packages.props` قالب و `template.json` قالب (هر سه `10.1.0`).

> `Poshteh.Core.ModuleKernel` و `Poshteh.Testing.Kit` بدون کد هستند و از 10.1.0 بسته‌بندی نمی‌شوند (T8). نسخه‌های قبلی آن‌ها در nuget.org را می‌توان Unlist یا Deprecate کرد.

## یادداشت انتشار (پیشنهادی)

- **ماژول جدید Identities**: مدیریت کاربر، نقش، Feature و Access به‌صورت ماژول درون‌پردازشی با یک خط `AddPoshtehIdentities`؛ بدون Login/Token؛ بسته به‌صورت پیش‌فرض؛ SQL Server.
- **قالب**: `dotnet new poshteh --with-identities`.
- **هسته** (سازگار با قبل): `AddPoshtehApplicationCore`، `AddPoshtehHandlersFrom`، `IBypassUnitOfWork`، `MessageLocalizerAdapter`؛ `JsonMessageLocalizer` پیام‌های resx ماژول‌ها را هم می‌خواند.
- **تغییر رفتاری**: ثبت‌های سفارشی `ICommandDispatcher`/`IQueryDispatcher`/`IClock`/… پیش از `AddApplicationService` دیگر بازنویسی نمی‌شوند؛ فراخوانی تکراری `AddApplicationService` Behaviorها و Handlerها را تکراری نمی‌کند.

## چک‌لیست پیش از Tag

1. بازبینی و Commit تغییرات.
2. CI (`ci.yml`) روی Commit آخر سبز باشد؛ تست‌های یکپارچه در CI بدون Skip روی SQL Server و PostgreSQL اجرا می‌شوند. محلی: `dotnet test Framework/Poshteh.slnx -c Release` با Docker روشن.
3. `bash Framework/tools/Test-TemplateMatrix.sh <feed> <work>` سبز.
4. (انجام شد در T8) `Poshteh.Core.ModuleKernel` و `Poshteh.Testing.Kit` بسته‌بندی نمی‌شوند؛ در صورت تمایل نسخه‌های قبلی را در nuget.org Unlist کنید.
5. `git tag v10.1.0 && git push origin v10.1.0`.

## کار آینده

سناریوی E (ارتقا با Migration دوم)، Provider غیر SQL Server، Outbox برای رویدادهای ماژول، Multi-tenancy، و ماژول Management.
