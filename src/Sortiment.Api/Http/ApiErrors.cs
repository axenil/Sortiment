using Sortiment.Core;

namespace Sortiment.Api.Http;

/// <summary>
/// The errors that the API itself reports, beside the domain's and storage's errors. Their codes start with
/// <c>request.</c>.
/// </summary>
internal static class ApiErrors
{
    public const string MalformedCode = "request.malformed";
    public const string NotFoundCode = "request.not_found";
    public const string UnknownReferenceCode = "request.unknown_reference";
    public const string SettingNotSupportedCode = "request.setting_not_supported";
    public const string ValueNotSupportedCode = "request.value_not_supported";
    public const string PreconditionRequiredCode = "request.precondition_required";
    public const string PreconditionFailedCode = "request.precondition_failed";
    public const string UnauthenticatedCode = "request.unauthenticated";
    public const string FailedCode = "request.failed";

    /// <summary>
    /// The context key that names the request field an error is about, for example <c>code</c> or <c>locales[1]</c>.
    /// </summary>
    public const string FieldKey = "field";

    public static ResultError Missing(string field) =>
        new ResultError(MalformedCode, $"The field '{field}' is required.").WithContext(FieldKey, field);

    public static ResultError OutOfRange(string field, string rule) =>
        new ResultError(MalformedCode, $"The field '{field}' {rule}.").WithContext(FieldKey, field);

    public static ResultError NotFound(string kind, string contextKey, string code) =>
        new ResultError(NotFoundCode, $"There is no {kind} '{code}'.").WithContext(contextKey, code);

    public static ResultError LabelNotFound(string kind, string code, Locale locale) =>
        new ResultError(NotFoundCode, $"The {kind} '{code}' has no label in locale '{locale}'.")
            .WithContext(ErrorContextKeys.Locale, locale.Code);

    public static ResultError UnknownReference(string field, string kind, string code) =>
        new ResultError(UnknownReferenceCode, $"There is no {kind} '{code}'.").WithContext(FieldKey, field);

    public static ResultError SettingNotSupported(string attribute, string type, string setting) =>
        new ResultError(
                SettingNotSupportedCode,
                $"Attribute '{attribute}' has type {type}, which has no {setting}.")
            .WithContext(ErrorContextKeys.Attribute, attribute);

    public static ResultError ValueNotSupported(string field, string attribute, string type) =>
        new ResultError(
                ValueNotSupportedCode,
                $"Attribute '{attribute}' has type {type}, whose values cannot be set through the API.")
            .WithContext(ErrorContextKeys.Attribute, attribute)
            .WithContext(FieldKey, field);

    public static ResultError PreconditionRequired() =>
        new(
            PreconditionRequiredCode,
            "A change needs an If-Match header with the ETag of the version it applies to. Get the resource to read its ETag.");

    public static ResultError PreconditionFailed(string kind, string code) =>
        new(
            PreconditionFailedCode,
            $"The {kind} '{code}' has changed since the version in If-Match. Get it again and reapply the change.");
}
