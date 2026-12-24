using Microsoft.Extensions.Logging;

namespace Gelyn.Diagnostics;

/// <summary>
///     Every record the tool writes, as methods generated at compile time by
///     <see cref="LoggerMessageAttribute"/>.
/// </summary>
[ExcludeFromCodeCoverage]
internal static partial class LogMessages
{
    /// <summary>
    ///     Reports how long it took to locate the files the site is built from.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="itemCount">
    ///     The number of source files the scan located, the pages and the files to copy together.
    /// </param>
    /// <param name="elapsedMilliseconds">
    ///     The duration of the scan, which reads directory metadata only.
    /// </param>
    [LoggerMessage(
        EventId = EventIds.SCAN_COMPLETED,
        EventName = nameof(EventIds.SCAN_COMPLETED),
        Level = LogLevel.Debug,
        SkipEnabledCheck = true,
        Message = "Scanned {ItemCount} source file(s) in {ElapsedMilliseconds:F2} ms")]
    internal static partial void LogScanCompleted(this ILogger logger, int itemCount, double elapsedMilliseconds);

    /// <summary>
    ///     Reports how long it took to read the located pages and render their Markdown.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="pageCount">
    ///     The number of pages that were rendered.
    /// </param>
    /// <param name="elapsedMilliseconds">
    ///     The duration of the render, including the time spent reading the files.
    /// </param>
    [LoggerMessage(
        EventId = EventIds.RENDER_COMPLETED,
        EventName = nameof(EventIds.RENDER_COMPLETED),
        Level = LogLevel.Debug,
        SkipEnabledCheck = true,
        Message = "Rendered {PageCount} page(s) in {ElapsedMilliseconds:F2} ms")]
    internal static partial void LogRenderCompleted(this ILogger logger, int pageCount, double elapsedMilliseconds);

    /// <summary>
    ///     Reports how long it took to compose the discovered pages into complete documents.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="pageCount">
    ///     The number of pages that were composed.
    /// </param>
    /// <param name="elapsedMilliseconds">
    ///     The share of the output pass attributed to composing, plus the time spent rendering the fragments
    ///     the pages share. Pages are composed and written on several threads at once, so composing has no
    ///     wall time of its own.
    /// </param>
    [LoggerMessage(
        EventId = EventIds.COMPOSE_COMPLETED,
        EventName = nameof(EventIds.COMPOSE_COMPLETED),
        Level = LogLevel.Debug,
        SkipEnabledCheck = true,
        Message = "Composed {PageCount} page(s) in {ElapsedMilliseconds:F2} ms")]
    internal static partial void LogComposeCompleted(this ILogger logger, int pageCount, double elapsedMilliseconds);

    /// <summary>
    ///     Reports how long it took to write the pages and the generated documents and to copy everything else
    ///     located, all of which land in the output directory.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="fileCount">
    ///     The number of output files that were written and copied, which exceeds the number of source files
    ///     by the generated documents.
    /// </param>
    /// <param name="elapsedMilliseconds">
    ///     The wall time from composing the generated documents to the last copy, minus the shares attributed to
    ///     removing and composing.
    /// </param>
    [LoggerMessage(
        EventId = EventIds.WRITE_COMPLETED,
        EventName = nameof(EventIds.WRITE_COMPLETED),
        Level = LogLevel.Debug,
        SkipEnabledCheck = true,
        Message = "Wrote {FileCount} output file(s) in {ElapsedMilliseconds:F2} ms")]
    internal static partial void LogWriteCompleted(this ILogger logger, int fileCount, double elapsedMilliseconds);

    /// <summary>
    ///     Reports how long it took to delete the output that no located file accounts for.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="fileCount">
    ///     The number of files that were deleted, which excludes the directories emptied by deleting them.
    /// </param>
    /// <param name="elapsedMilliseconds">
    ///     The duration of the prune, which walks the whole output directory whether or not it deletes
    ///     anything.
    /// </param>
    [LoggerMessage(
        EventId = EventIds.REMOVE_COMPLETED,
        EventName = nameof(EventIds.REMOVE_COMPLETED),
        Level = LogLevel.Debug,
        SkipEnabledCheck = true,
        Message = "Removed {FileCount} file(s) in {ElapsedMilliseconds:F2} ms")]
    internal static partial void LogRemoveCompleted(this ILogger logger, int fileCount, double elapsedMilliseconds);

    /// <summary>
    ///     Reports what the build allocated on the managed heap and what collecting it cost.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="allocatedMegabytes">
    ///     The managed memory the build allocated, in megabytes.
    /// </param>
    /// <param name="pauseMilliseconds">
    ///     How long the collections paused the build in total.
    /// </param>
    /// <param name="gen0Count">
    ///     The number of generation 0 collections during the build.
    /// </param>
    /// <param name="gen1Count">
    ///     The number of generation 1 collections during the build, each of which also collected generation 0.
    /// </param>
    /// <param name="gen2Count">
    ///     The number of generation 2 collections during the build, each of which also collected the lower two.
    /// </param>
    [LoggerMessage(
        EventId = EventIds.GARBAGE_COLLECTED,
        EventName = nameof(EventIds.GARBAGE_COLLECTED),
        Level = LogLevel.Debug,
        SkipEnabledCheck = true,
        Message = "Allocated {AllocatedMegabytes:F1} MB, paused {PauseMilliseconds:F2} ms for {Gen0Count}/{Gen1Count}/{Gen2Count} collection(s)")]
    internal static partial void LogGarbageCollected(
        this ILogger logger,
        double allocatedMegabytes,
        double pauseMilliseconds,
        int gen0Count,
        int gen1Count,
        int gen2Count);

    /// <summary>
    ///     Reports how long the whole build took.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="fileCount">
    ///     The number of files the build wrote, copied and deleted, which is the same total the command
    ///     reports to standard output.
    /// </param>
    /// <param name="elapsedMilliseconds">
    ///     The duration of the build as a whole.
    /// </param>
    [LoggerMessage(
        EventId = EventIds.BUILD_COMPLETED,
        EventName = nameof(EventIds.BUILD_COMPLETED),
        Level = LogLevel.Debug,
        SkipEnabledCheck = true,
        Message = "Processed {FileCount} file(s) in {ElapsedMilliseconds:F2} ms")]
    internal static partial void LogBuildCompleted(this ILogger logger, int fileCount, double elapsedMilliseconds);

    /// <summary>
    ///     Reports how long the tool took to become ready to run a command.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="elapsedMilliseconds">
    ///     The duration from the first statement of <c>Program.Main</c> to the dispatch of the parsed command,
    ///     which excludes the process and runtime start that precedes it.
    /// </param>
    [LoggerMessage(
        EventId = EventIds.STARTUP_COMPLETED,
        EventName = nameof(EventIds.STARTUP_COMPLETED),
        Level = LogLevel.Debug,
        Message = "Started in {ElapsedMilliseconds:F2} ms")]
    internal static partial void LogStartupCompleted(this ILogger logger, double elapsedMilliseconds);

    /// <summary>
    ///     Reports that the feed was asked for and nothing was written, because every link it carries is
    ///     absolute and only the base URL supplies the origin.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <remarks>
    ///     A warning and not a failure, because the base URL is supplied per run in the workflows this is
    ///     built by, so a build that declares none locally is the ordinary case and not a mistake.
    /// </remarks>
    [LoggerMessage(
        EventId = EventIds.FEED_SKIPPED_WITHOUT_BASE_URL,
        EventName = nameof(EventIds.FEED_SKIPPED_WITHOUT_BASE_URL),
        Level = LogLevel.Warning,
        Message = "Skipped the feed, because the configuration declares no base URL")]
    internal static partial void LogFeedSkippedWithoutBaseUrl(this ILogger logger);

    /// <summary>
    ///     Reports that the feed was asked for and nothing was written, because no page qualified as an entry.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    [LoggerMessage(
        EventId = EventIds.FEED_SKIPPED_WITHOUT_ENTRIES,
        EventName = nameof(EventIds.FEED_SKIPPED_WITHOUT_ENTRIES),
        Level = LogLevel.Warning,
        Message = "Skipped the feed, because no page declares both enableFeed and a date")]
    internal static partial void LogFeedSkippedWithoutEntries(this ILogger logger);

    /// <summary>
    ///     Reports that one page asking to be published by the feed was left out of it, because Atom requires
    ///     a date on every entry and the page declares none.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="path">
    ///     The absolute path of the page's source file, which is the file the declaration is edited in.
    /// </param>
    [LoggerMessage(
        EventId = EventIds.FEED_ENTRY_SKIPPED,
        EventName = nameof(EventIds.FEED_ENTRY_SKIPPED),
        Level = LogLevel.Warning,
        Message = "Left {Path} out of the feed, because it declares enableFeed without a date")]
    internal static partial void LogFeedEntrySkipped(this ILogger logger, string path);

    /// <summary>
    ///     Reports that the sitemap was asked for and nothing was written, because every location it carries
    ///     is absolute and only the base URL supplies the origin.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <remarks>
    ///     A warning and not a failure, for the reason the feed's equivalent gives: the base URL is supplied
    ///     per run in the workflows this is built by, so a build that declares none locally is the ordinary
    ///     case and not a mistake.
    /// </remarks>
    [LoggerMessage(
        EventId = EventIds.SITEMAP_SKIPPED_WITHOUT_BASE_URL,
        EventName = nameof(EventIds.SITEMAP_SKIPPED_WITHOUT_BASE_URL),
        Level = LogLevel.Warning,
        Message = "Skipped the sitemap, because the configuration declares no base URL")]
    internal static partial void LogSitemapSkippedWithoutBaseUrl(this ILogger logger);

    /// <summary>
    ///     Reports that the sitemap lists more locations or takes more bytes than the protocol allows, so that a
    ///     crawler may reject it.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="locations">
    ///     The number of locations the sitemap lists.
    /// </param>
    /// <param name="bytes">
    ///     The size of the sitemap in bytes, uncompressed.
    /// </param>
    /// <remarks>
    ///     A warning and not a failure, because the sitemap is still written and the rest of the site is
    ///     unaffected. Splitting it into a sitemap index is not supported yet.
    /// </remarks>
    [LoggerMessage(
        EventId = EventIds.SITEMAP_LIMIT_EXCEEDED,
        EventName = nameof(EventIds.SITEMAP_LIMIT_EXCEEDED),
        Level = LogLevel.Warning,
        Message = "The sitemap lists {Locations} locations in {Bytes} bytes, past the protocol's limit of 50,000 locations or 52,428,800 bytes, so a crawler may reject it")]
    internal static partial void LogSitemapLimitExceeded(this ILogger logger, int locations, int bytes);

    /// <summary>
    ///     Reports that one page declares a front matter key that no setting reads, which is how a misspelled
    ///     key such as <c>titel</c> surfaces, since the setting it was meant to be takes no effect.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="key">
    ///     The key as written in the block.
    /// </param>
    /// <param name="line">
    ///     The one-based line of the source file the key is declared on.
    /// </param>
    /// <param name="path">
    ///     The absolute path of the page's source file, which is the file the key is edited in.
    /// </param>
    /// <remarks>
    ///     A warning and not a failure, because every page is rendered before the first is written, so a
    ///     failure would cost the whole build its output over one key.
    /// </remarks>
    [LoggerMessage(
        EventId = EventIds.FRONT_MATTER_KEY_IGNORED,
        EventName = nameof(EventIds.FRONT_MATTER_KEY_IGNORED),
        Level = LogLevel.Warning,
        Message = "Ignored {Key} on line {Line} of {Path}, because it is not a front matter key")]
    internal static partial void LogFrontMatterKeyIgnored(this ILogger logger, string key, int line, string path);

    /// <summary>
    ///     Reports that one page declares a front matter value that the setting meant for it rejects, such as
    ///     a date not written as <c>yyyy-MM-dd</c>, since the setting keeps its default.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="key">
    ///     The key the value is declared under, as written in the block.
    /// </param>
    /// <param name="line">
    ///     The one-based line of the source file the value is declared on.
    /// </param>
    /// <param name="path">
    ///     The absolute path of the page's source file, which is the file the value is edited in.
    /// </param>
    /// <param name="reason">
    ///     Why the value was rejected, as a clause that completes "because".
    /// </param>
    /// <remarks>
    ///     A warning and not a failure, for the reason <see cref="LogFrontMatterKeyIgnored"/> gives.
    /// </remarks>
    [LoggerMessage(
        EventId = EventIds.FRONT_MATTER_VALUE_IGNORED,
        EventName = nameof(EventIds.FRONT_MATTER_VALUE_IGNORED),
        Level = LogLevel.Warning,
        Message = "Ignored the value of {Key} on line {Line} of {Path}, because {Reason}")]
    internal static partial void LogFrontMatterValueIgnored(this ILogger logger, string key, int line, string path, string reason);

    /// <summary>
    ///     Reports that one page's source holds byte sequences that are not valid UTF-8, once per file and at
    ///     the line of the first.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="line">
    ///     The one-based line of the source file that holds the first such sequence.
    /// </param>
    /// <param name="path">
    ///     The absolute path of the page's source file, which is the file to save as UTF-8.
    /// </param>
    /// <remarks>
    ///     A warning and not a failure, because the page is still readable around the replaced bytes. The
    ///     warning keeps a file saved in another encoding, such as Windows-1252, from going unnoticed.
    /// </remarks>
    [LoggerMessage(
        EventId = EventIds.INVALID_UTF8_REPLACED,
        EventName = nameof(EventIds.INVALID_UTF8_REPLACED),
        Level = LogLevel.Warning,
        Message = "Replaced bytes that are not valid UTF-8 with U+FFFD, the first on line {Line} of {Path}")]
    internal static partial void LogInvalidUtf8Replaced(this ILogger logger, int line, string path);

    /// <summary>
    ///     Reports that one file of the configured theme was not written, because a file of the same name at
    ///     the root of the content directory replaces it.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="fileName">
    ///     The name of the theme's file, which is also its path relative to the output root.
    /// </param>
    /// <param name="theme">
    ///     The name of the configured theme.
    /// </param>
    /// <param name="path">
    ///     The absolute path of the file that replaces it, which is the file to delete once the theme's own
    ///     should apply again.
    /// </param>
    /// <remarks>
    ///     A warning and not a failure, because such a copy is how an edit to a theme is previewed under
    ///     <c>gelyn serve</c>. The warning keeps a copy left behind afterwards from going unnoticed.
    /// </remarks>
    [LoggerMessage(
        EventId = EventIds.THEME_FILE_REPLACED,
        EventName = nameof(EventIds.THEME_FILE_REPLACED),
        Level = LogLevel.Warning,
        Message = "Skipped {FileName} of theme {Theme}, because {Path} replaces it")]
    internal static partial void LogThemeFileReplaced(this ILogger logger, string fileName, string theme, string path);

    /// <summary>
    ///     Reports the directory the preview server answers from and the address it answers on.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="directory">
    ///     The absolute path of the output directory, which is the only directory a request can reach.
    /// </param>
    /// <param name="address">
    ///     The bound address, which is a loopback prefix.
    /// </param>
    /// <remarks>
    ///     Decorated with <see cref="LoggerMessageAttribute"/> without <c>SkipEnabledCheck</c> because the arguments
    ///     are already in hand at every call site, so the generated level check is the only guard the record needs.
    /// </remarks>
    [LoggerMessage(
        EventId = EventIds.SERVER_STARTED,
        EventName = nameof(EventIds.SERVER_STARTED),
        Level = LogLevel.Debug,
        Message = "Serving {Directory} at {Address}")]
    internal static partial void LogServerStarted(this ILogger logger, string directory, string address);

    /// <summary>
    ///     Reports a request the preview server could not answer, which it survives.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="exception">
    ///     The exception the answer failed with.
    /// </param>
    /// <param name="method">
    ///     The HTTP method of the request.
    /// </param>
    /// <param name="path">
    ///     The path of the requested URL.
    /// </param>
    [LoggerMessage(
        EventId = EventIds.ANSWER_FAILED,
        EventName = nameof(EventIds.ANSWER_FAILED),
        Level = LogLevel.Error,
        Message = "Could not answer {Method} {Path}")]
    internal static partial void LogAnswerFailed(this ILogger logger, Exception exception, string method, string path);

    /// <summary>
    ///     Reports how many entries the watchers saw change before the debounce window closed.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="changeCount">
    ///     The number of distinct entries that changed, which is one for a single save and more for the burst
    ///     a formatter on save produces.
    /// </param>
    /// <param name="path">
    ///     The absolute path of the change that opened the window.
    /// </param>
    [LoggerMessage(
        EventId = EventIds.CHANGE_DETECTED,
        EventName = nameof(EventIds.CHANGE_DETECTED),
        Level = LogLevel.Debug,
        Message = "Detected {ChangeCount} change(s) starting at {Path}")]
    internal static partial void LogChangeDetected(this ILogger logger, int changeCount, string path);

    /// <summary>
    ///     Reports that the configuration file was read again, which is what makes the options monitor hand
    ///     out the values it now holds.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="path">
    ///     The absolute path of the configuration file that was read.
    /// </param>
    [LoggerMessage(
        EventId = EventIds.CONFIGURATION_RELOADED,
        EventName = nameof(EventIds.CONFIGURATION_RELOADED),
        Level = LogLevel.Debug,
        Message = "Reloaded {Path}")]
    internal static partial void LogConfigurationReloaded(this ILogger logger, string path);

    /// <summary>
    ///     Reports how long one rebuild took.
    /// </summary>
    /// <param name="logger">
    ///     The logger the record is written to.
    /// </param>
    /// <param name="fileCount">
    ///     The number of files the rebuild wrote, copied and deleted, which is the same total the one line it
    ///     reports to standard output carries.
    /// </param>
    /// <param name="elapsedMilliseconds">
    ///     The duration of the rebuild, covering the configuration reload that may precede it but not the
    ///     debounce window that does, which is deliberate waiting and not work.
    /// </param>
    [LoggerMessage(
        EventId = EventIds.REBUILD_COMPLETED,
        EventName = nameof(EventIds.REBUILD_COMPLETED),
        Level = LogLevel.Debug,
        Message = "Rebuilt {FileCount} file(s) in {ElapsedMilliseconds:F2} ms")]
    internal static partial void LogRebuildCompleted(this ILogger logger, int fileCount, double elapsedMilliseconds);
}
