using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace EduTracking.Web.Infrastructure;

/// <summary>
/// Makes every form label and validation message translatable without touching each model:
/// a property with no [Display] gets its name spelled out ("PhoneNumber" becomes "Phone
/// number"), and a validation attribute with no message gets an English template. Both then go
/// through <see cref="TextLocalizer"/> like every other text.
/// </summary>
public sealed partial class LocalizedMetadata : IDisplayMetadataProvider, IValidationMetadataProvider
{
    public void CreateDisplayMetadata(DisplayMetadataProviderContext context)
    {
        if (context.Key.MetadataKind != ModelMetadataKind.Property
            || context.DisplayMetadata.DisplayName is not null
            || context.Key.Name is not { } name)
        {
            return;
        }

        var label = Spell(name);
        context.DisplayMetadata.DisplayName = () => T(label);
    }

    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        foreach (var attribute in context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
        {
            if (!string.IsNullOrEmpty(attribute.ErrorMessage) || attribute.ErrorMessageResourceType is not null)
            {
                continue;
            }

            attribute.ErrorMessage = attribute switch
            {
                RequiredAttribute => N("{0} is required."),
                StringLengthAttribute { MinimumLength: > 0 } => N("{0} must be between {2} and {1} characters."),
                StringLengthAttribute => N("{0} can be at most {1} characters."),
                MaxLengthAttribute => N("{0} can be at most {1} characters."),
                MinLengthAttribute => N("{0} must be at least {1} characters."),
                RangeAttribute => N("{0} must be between {1} and {2}."),
                EmailAddressAttribute => N("Enter a valid email address."),
                PhoneAttribute => N("Enter a valid phone number."),
                UrlAttribute => N("Enter a full web address starting with http:// or https://."),
                CompareAttribute => N("{0} and {1} do not match."),
                RegularExpressionAttribute => N("{0} is not in the expected format."),
                _ => null
            };
        }
    }

    /// <summary>"TimeZoneId" becomes "Time zone", "UserName" becomes "User name".</summary>
    public static string Spell(string name)
    {
        var trimmed = name.EndsWith("Id", StringComparison.Ordinal) && name.Length > 2 ? name[..^2] : name;
        var words = Words().Matches(trimmed).Select(m => m.Value).ToList();
        if (words.Count == 0)
        {
            return name;
        }

        return string.Join(' ', words.Select((w, i) => i == 0 ? w : w.ToLowerInvariant()));
    }

    [GeneratedRegex("[A-Z]+(?![a-z])|[A-Z]?[a-z]+|[0-9]+")]
    private static partial Regex Words();

    /// <summary>Model binding messages (bad number, missing value) in the current language.</summary>
    public static void Configure(MvcOptions options)
    {
        options.ModelMetadataDetailsProviders.Add(new LocalizedMetadata());

        var m = options.ModelBindingMessageProvider;
        m.SetAttemptedValueIsInvalidAccessor((value, field) => T("\"{0}\" is not a valid value for {1}.", value, field));
        m.SetMissingBindRequiredValueAccessor(field => T("{0} is required.", field));
        m.SetMissingKeyOrValueAccessor(() => T("A value is required."));
        m.SetMissingRequestBodyRequiredValueAccessor(() => T("A value is required."));
        m.SetNonPropertyAttemptedValueIsInvalidAccessor(value => T("\"{0}\" is not a valid value.", value));
        m.SetNonPropertyUnknownValueIsInvalidAccessor(() => T("The value is not valid."));
        m.SetNonPropertyValueMustBeANumberAccessor(() => T("Enter a number."));
        m.SetUnknownValueIsInvalidAccessor(field => T("The value for {0} is not valid.", field));
        m.SetValueIsInvalidAccessor(value => T("\"{0}\" is not valid.", value));
        m.SetValueMustBeANumberAccessor(field => T("{0} must be a number.", field));
        m.SetValueMustNotBeNullAccessor(value => T("A value is required."));
    }
}
