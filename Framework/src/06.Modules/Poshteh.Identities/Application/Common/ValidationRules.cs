using System.Net.Mail;
using Poshteh.Core.ApplicationService.Validations;

namespace Poshteh.Identities.Application.Common;

/// <summary>Small helpers that collect every input error so the client gets them all in one 400 response.</summary>
internal static class ValidationRules
{
    public static void Required(this List<ValidationError> errors, string? value, string property, string code)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add(new ValidationError(property, code));
        }
    }

    public static void MaxLength(this List<ValidationError> errors, string? value, int maxLength, string property, string code)
    {
        if (value is not null && value.Length > maxLength)
        {
            errors.Add(new ValidationError(property, code));
        }
    }

    public static void OptionalEmail(this List<ValidationError> errors, string? value, string property)
    {
        if (!string.IsNullOrWhiteSpace(value) && !MailAddress.TryCreate(value.Trim(), out _))
        {
            errors.Add(new ValidationError(property, "Identities.Validation.EmailInvalid"));
        }
    }

    /// <summary>Only an absolute <c>https</c> address: rejects <c>javascript:</c>, <c>data:</c>, <c>http:</c> and relative values.</summary>
    public static void OptionalHttpsUrl(this List<ValidationError> errors, string? value, string property, string code)
    {
        if (!string.IsNullOrWhiteSpace(value) &&
            !(Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length > 0))
        {
            errors.Add(new ValidationError(property, code));
        }
    }

    public static void Positive(this List<ValidationError> errors, long value, string property)
    {
        if (value <= 0)
        {
            errors.Add(new ValidationError(property, "Identities.Validation.IdInvalid"));
        }
    }
}
