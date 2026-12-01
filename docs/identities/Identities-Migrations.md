# Migrationهای ماژول Identities

## مشخصات

| مورد | مقدار |
|---|---|
| Provider | فقط SQL Server |
| Schema | `identity` (ثابت؛ داخل Migration کامپایل شده) |
| جدول تاریخچه | `identity.__EFMigrationsHistory` (جدا از برنامه) |
| Assembly | `Poshteh.Identities` (`MigrationsAssembly` صریح) |
| Migration فعلی | `20261112135238_InitialCreate`: ۱۲ جدول + جدول تاریخچه، با یک ردیف `AccessStamps` |
| Context | `IdentitiesDbContext` (`internal`)؛ ابزار ef آن را از DI میزبان پیدا می‌کند |

## توسعه

`appsettings.Development.json` قالب `ApplyMigrationsOnStartup` را روشن می‌کند و یک `SetupKey` تصادفی، مخصوص همان برنامه، دارد. `EnsureCreated` هرگز برای Identities استفاده نمی‌شود.

## Production

Migration هنگام شروع **اجرا نشود**. میزبانی که فقط NuGet دارد:

```bash
dotnet add package Microsoft.EntityFrameworkCore.Design      # فقط برای ابزار
dotnet ef migrations script --idempotent --context IdentitiesDbContext -o identities.sql
dotnet ef migrations bundle --context IdentitiesDbContext -o efbundle
./efbundle --connection "Server=...;Database=MyApp_Identities;..."
```

هر دو مسیر با پکیج محلی واقعاً اجرا شدند؛ Bundle بدون `appsettings.json` و فقط با `--connection` کار کرد و اجرای دوم تغییری نداد ([Identities-Testing.md](Identities-Testing.md)). پس از Migration، یک بار `POST {prefix}/initial` را با `Identities:SetupKey` صدا بزنید و سپس کلید را حذف کنید ([Identities-Integration.md](Identities-Integration.md)، بخش 3.1). روی دیتابیس Migrate‌نشده، این Endpoint خطای `Identities.Initial.DatabaseNotMigrated.Conflict` می‌دهد.

## دیتابیس مشترک با برنامه

Connection جدا توصیه می‌شود. اگر یکی باشد و برنامه `EnsureCreated` دارد: `EnsureCreated` وقتی جدولی در دیتابیس باشد، **هیچ کاری نمی‌کند**؛ پس اگر Identities زودتر Migrate شود، جدول‌های برنامه ساخته نمی‌شوند. در این حالت برنامه هم باید Migration داشته باشد. (قالب این مشکل را ندارد: نمونه‌ی Ordering روی SQLite جداست.)

## ارتقا

نسخه‌های آینده‌ی پکیج Migrationهای تازه را در همین Assembly می‌آورند؛ همان Script/Bundle نسخه‌ی جدید را اجرا کنید. FK از دیتابیس برنامه به جدول‌های `identity` الزامی نیست و توصیه نمی‌شود.

## برای نگهدارنده‌ها: ساخت Migration تازه

```bash
cd Framework
dotnet ef migrations add <Name> -p src/06.Modules/Poshteh.Identities -s tools/Poshteh.Identities.Design -o Infrastructure/Persistence/Migrations
```

پس از ساخت، کلاس Migration را `internal` کنید (تست معماری سطح عمومی را کنترل می‌کند).
