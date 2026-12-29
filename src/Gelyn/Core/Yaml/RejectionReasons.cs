using Gelyn.Core.Internals;

namespace Gelyn.Core.Yaml;

/// <summary>
///     The reasons a member rejects the value declared for it, each a clause that completes "because".
/// </summary>
internal static class RejectionReasons
{
    /// <summary>
    ///     A list is declared where text is expected.
    /// </summary>
    internal const string ListAsText = "a list is not text";

    /// <summary>
    ///     A list is declared where a date is expected.
    /// </summary>
    internal const string ListAsDate = $"a list is not a date written as {DateFormat.Machine}";

    /// <summary>
    ///     A list is declared where a boolean is expected.
    /// </summary>
    internal const string ListAsBoolean = "a list is not true or false";

    /// <summary>
    ///     A list is declared where a language tag is expected.
    /// </summary>
    internal const string ListAsLanguage = "a list is not a BCP 47 language tag";

    /// <summary>
    ///     A list is declared where a whole number is expected.
    /// </summary>
    internal const string ListAsInteger = "a list is not a whole number";

    /// <summary>
    ///     A navigation order is declared by the landing page, which the navigation always lists first.
    /// </summary>
    internal const string NavigationOrderOfLandingPage = "the landing page always comes first in the navigation";

    /// <summary>
    ///     An entry without text, or with white space alone, is declared in a list of categories.
    /// </summary>
    internal const string EmptyCategory = "an empty entry is not a category";

    /// <summary>
    ///     Describes text that is no date.
    /// </summary>
    /// <param name="text">
    ///     The text that is declared.
    /// </param>
    /// <returns>
    ///     The reason, which quotes the text.
    /// </returns>
    internal static string DescribeDate(ReadOnlySpan<char> text) => $"'{text}' is not a date written as {DateFormat.Machine}";

    /// <summary>
    ///     Describes text that is no boolean.
    /// </summary>
    /// <param name="text">
    ///     The text that is declared.
    /// </param>
    /// <returns>
    ///     The reason, which quotes the text.
    /// </returns>
    internal static string DescribeBoolean(ReadOnlySpan<char> text) => $"'{text}' is not true or false";

    /// <summary>
    ///     Describes text that is no whole number.
    /// </summary>
    /// <param name="text">
    ///     The text that is declared.
    /// </param>
    /// <returns>
    ///     The reason, which quotes the text.
    /// </returns>
    internal static string DescribeInteger(ReadOnlySpan<char> text) => $"'{text}' is not a whole number, such as 1 or -1";

    /// <summary>
    ///     Describes text that is no language tag.
    /// </summary>
    /// <param name="text">
    ///     The text that is declared.
    /// </param>
    /// <returns>
    ///     The reason, which quotes the text.
    /// </returns>
    internal static string DescribeLanguage(ReadOnlySpan<char> text) =>
        $"'{text}' is not a BCP 47 language tag, such as 'en' or 'de-DE'";

    /// <summary>
    ///     Describes text that is declared where a list is expected.
    /// </summary>
    /// <param name="text">
    ///     The text that is declared.
    /// </param>
    /// <returns>
    ///     The reason, which quotes the text.
    /// </returns>
    internal static string DescribeList(ReadOnlySpan<char> text) => $"'{text}' is not a list";
}
