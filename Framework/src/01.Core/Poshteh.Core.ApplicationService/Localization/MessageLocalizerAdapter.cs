using System.Globalization;
using Poshteh.Core.Contract.Localization;
using Poshteh.Core.Domain;

namespace Poshteh.Core.ApplicationService.Localization;

/// <summary>
/// Gives any <see cref="IMessageLocalizer"/> (e.g. the resx localizer) the <see cref="IJsonMessageLocalizer"/>
/// convenience surface, so <c>BaseApiController</c> and <c>LocalizationValidationExceptionFilter</c> also work in
/// hosts that never call <c>AddPoshtehJsonLocalization</c>. The request culture is
/// <see cref="CultureInfo.CurrentUICulture"/>; the <c>Get</c> fallbacks match the JSON localizer
/// (missing → code, or <c>code|arg1|arg2</c>).
/// </summary>
public sealed class MessageLocalizerAdapter(IMessageLocalizer inner) : IJsonMessageLocalizer
{
    private readonly IMessageLocalizer _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public string Get(string code) => GetForCulture(CultureInfo.CurrentUICulture, code, []);

    public string Get(string code, params object[] args) => GetForCulture(CultureInfo.CurrentUICulture, code, args);

    public string Get(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        var culture = CultureInfo.CurrentUICulture;
        var args = error.Args;
        if (args.Length == 0 || !args.All(arg => arg is string))
        {
            return GetForCulture(culture, error.Code, args);
        }

        var parts = args
            .Cast<string>()
            .Where(part => !string.IsNullOrWhiteSpace(part))
            .Select(part => _inner.TryLocalize(part, culture: culture) ?? part)
            .ToArray();

        return parts.Length switch
        {
            0 => GetForCulture(culture, error.Code, []),
            1 => GetForCulture(culture, error.Code, [parts[0]]),
            _ => GetForCulture(
                culture,
                error.Code,
                [string.Join(culture.Name.StartsWith("fa", StringComparison.OrdinalIgnoreCase) ? "؛ " : "; ", parts)])
        };
    }

    public string GetForCulture(string culture, string code, params object[] args)
    {
        CultureInfo cultureInfo;
        try
        {
            cultureInfo = string.IsNullOrWhiteSpace(culture) ? CultureInfo.CurrentUICulture : CultureInfo.GetCultureInfo(culture);
        }
        catch (CultureNotFoundException)
        {
            cultureInfo = CultureInfo.CurrentUICulture;
        }

        return GetForCulture(cultureInfo, code, args);
    }

    public string Localize(string key, IReadOnlyList<object>? args = null, string? explicitMessage = null, CultureInfo? culture = null) =>
        _inner.Localize(key, args, explicitMessage, culture);

    public string Localize(Error error, CultureInfo? culture = null) => _inner.Localize(error, culture);

    public string? TryLocalize(string key, IReadOnlyList<object>? args = null, CultureInfo? culture = null) =>
        _inner.TryLocalize(key, args, culture);

    private string GetForCulture(CultureInfo culture, string code, object[] args)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return string.Empty;
        }

        args ??= [];
        return _inner.TryLocalize(code, args.Length == 0 ? null : args, culture)
            ?? (args.Length == 0 ? code : code + "|" + string.Join("|", args));
    }
}
