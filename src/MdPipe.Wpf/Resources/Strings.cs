using System.Globalization;
using System.Resources;

namespace MdPipe.Wpf.Resources;

/// <summary>
/// The interface text, in whichever language Windows is set to.
/// </summary>
/// <remarks>
/// Generated from Strings.resx and committed rather than produced during the build: WPF compiles
/// XAML through a temporary project that does not see MSBuild-generated sources, which left the
/// class missing for half of every build. Regenerate it whenever the .resx changes.
/// <para>
/// No culture is forced anywhere. <see cref="ResourceManager"/> follows CurrentUICulture, which
/// Windows sets from the display language, so a Spanish machine gets Spanish and the rest get the
/// neutral English.
/// </para>
/// </remarks>
public static class Strings
{
    public static ResourceManager ResourceManager { get; } =
        new("MdPipe.Wpf.Resources.Strings", typeof(Strings).Assembly);

    /// <summary>Left null on purpose so the resource manager uses the machine's UI culture.</summary>
    public static CultureInfo? Culture { get; set; }

    private static string Get(string key) => ResourceManager.GetString(key, Culture) ?? key;

    /// <summary>MdPipe - Markdown Converter</summary>
    public static string WindowTitle => Get("WindowTitle");

    /// <summary>Convert your documents to Markdown. Hassle-free.</summary>
    public static string Tagline => Get("Tagline");

    /// <summary>Reinstall</summary>
    public static string Reinstall => Get("Reinstall");

    /// <summary>Drag your files here</summary>
    public static string DropTitle => Get("DropTitle");

    /// <summary>or click to choose them · PDF, Word, Excel, PowerPoint, HTML, Outlook…</summary>
    public static string DropSubtitle => Get("DropSubtitle");

    /// <summary>No files added yet.</summary>
    public static string NoFilesYet => Get("NoFilesYet");

    /// <summary>Try every file in a folder, not just known formats</summary>
    public static string TryEveryFile => Get("TryEveryFile");

    /// <summary>Useful for files with a wrong or missing extension. The engine decides by what is inside.</summary>
    public static string TryEveryFileTip => Get("TryEveryFileTip");

    /// <summary>What can it convert?</summary>
    public static string WhatCanItConvert => Get("WhatCanItConvert");

    /// <summary>Save to:</summary>
    public static string SaveTo => Get("SaveTo");

    /// <summary>Change…</summary>
    public static string Change => Get("Change");

    /// <summary>Clear list</summary>
    public static string ClearList => Get("ClearList");

    /// <summary>Open folder</summary>
    public static string OpenFolder => Get("OpenFolder");

    /// <summary>Cancel</summary>
    public static string Cancel => Get("Cancel");

    /// <summary>Convert to Markdown</summary>
    public static string ConvertToMarkdown => Get("ConvertToMarkdown");

    /// <summary>About</summary>
    public static string About => Get("About");

    /// <summary>Next to each original file</summary>
    public static string NextToEachOriginal => Get("NextToEachOriginal");

    /// <summary>Starting…</summary>
    public static string Starting => Get("Starting");

    /// <summary>Reinstalling the environment…</summary>
    public static string Reinstalling => Get("Reinstalling");

    /// <summary>Ready · MarkItDown {0}</summary>
    public static string ReadyWithVersion => Get("ReadyWithVersion");

    /// <summary>Converting files…</summary>
    public static string ConvertingFiles => Get("ConvertingFiles");

    /// <summary>Done · {0} files converted</summary>
    public static string DoneCount => Get("DoneCount");

    /// <summary>Done · 1 file converted</summary>
    public static string DoneCountOne => Get("DoneCountOne");

    /// <summary>Cancelled · {0} files converted so far</summary>
    public static string CancelledCount => Get("CancelledCount");

    /// <summary>Cancelled · 1 file converted so far</summary>
    public static string CancelledCountOne => Get("CancelledCountOne");

    /// <summary>Finished with warnings · {0}/{1} converted</summary>
    public static string FinishedWithWarnings => Get("FinishedWithWarnings");

    /// <summary>Done · converted: {0} · skipped: {1}</summary>
    public static string DoneWithSkipped => Get("DoneWithSkipped");

    /// <summary>· {0} renamed to avoid overwriting</summary>
    public static string RenamedNote => Get("RenamedNote");

    /// <summary>· 1 renamed to avoid overwriting</summary>
    public static string RenamedNoteOne => Get("RenamedNoteOne");

    /// <summary>Looking through folders...</summary>
    public static string Scanning => Get("Scanning");

    /// <summary>Looking through folders... {0} files found</summary>
    public static string ScanningFound => Get("ScanningFound");

    /// <summary>Looking through folders... 1 file found</summary>
    public static string ScanningFoundOne => Get("ScanningFoundOne");

    /// <summary>Search stopped. {0} files were added.</summary>
    public static string ScanCancelled => Get("ScanCancelled");

    /// <summary>Search stopped. 1 file was added.</summary>
    public static string ScanCancelledOne => Get("ScanCancelledOne");

    /// <summary>MdPipe {0} is available. You are on {1}.</summary>
    public static string UpdateAvailable => Get("UpdateAvailable");

    /// <summary>MdPipe {0} is available and your version, {1}, has a known problem.</summary>
    public static string UpdateCritical => Get("UpdateCritical");

    /// <summary>Update now</summary>
    public static string UpdateInstall => Get("UpdateInstall");

    /// <summary>Update MdPipe</summary>
    public static string UpdateConfirmTitle => Get("UpdateConfirmTitle");

    /// <summary>MdPipe will download version {0}, check it, and restart itself.</summary>
    public static string UpdateConfirmBody => Get("UpdateConfirmBody");

    /// <summary>Restarting into the new version...</summary>
    public static string UpdateRestarting => Get("UpdateRestarting");

    /// <summary>The update did not go through. Nothing was changed.</summary>
    public static string UpdateFailedStatus => Get("UpdateFailedStatus");

    /// <summary>Update not installed</summary>
    public static string UpdateFailedTitle => Get("UpdateFailedTitle");

    /// <summary>MdPipe could not update itself:</summary>
    public static string UpdateFailedBody => Get("UpdateFailedBody");

    /// <summary>Couldn't open your browser. The address is:</summary>
    public static string OpenLinkFailedTitle => Get("OpenLinkFailedTitle");

    /// <summary>MdPipe was updated</summary>
    public static string RestartFailedTitle => Get("RestartFailedTitle");

    /// <summary>The update was installed, but the new version wouldn't start from here. Close MdPipe and open it again.</summary>
    public static string RestartFailedBody => Get("RestartFailedBody");

    /// <summary>Some files are already there</summary>
    public static string OverwriteTitle => Get("OverwriteTitle");

    /// <summary>One of these documents already has a Markdown file with the same name next to it.</summary>
    public static string OverwriteBodyOne => Get("OverwriteBodyOne");

    /// <summary>{0} of these documents already have a Markdown file with the same name next to them.</summary>
    public static string OverwriteBody => Get("OverwriteBody");

    /// <summary>The details are saved in {0}</summary>
    public static string LogHint => Get("LogHint");

    /// <summary>MdPipe {0} is out and might fix this. You have {1}.</summary>
    public static string UpdateMightFix => Get("UpdateMightFix");

    /// <summary>Get it</summary>
    public static string UpdateGetIt => Get("UpdateGetIt");

    /// <summary>Hide this until next time</summary>
    public static string UpdateDismiss => Get("UpdateDismiss");

    /// <summary>Skipped 1 folder you do not have permission to read.</summary>
    public static string SkippedFolderOne => Get("SkippedFolderOne");

    /// <summary>Skipped {0} folders you do not have permission to read.</summary>
    public static string SkippedFolderMany => Get("SkippedFolderMany");

    /// <summary>Python is missing. Install Python 3.10 or later and reopen the app.</summary>
    public static string PythonMissingStatus => Get("PythonMissingStatus");

    /// <summary>Python missing</summary>
    public static string PythonMissingTitle => Get("PythonMissingTitle");

    /// <summary>MdPipe needs Python 3.10 or later installed on the system. Download it for free from py...</summary>
    public static string PythonMissingBody => Get("PythonMissingBody");

    /// <summary>Couldn't finish setting up MarkItDown.</summary>
    public static string SetupUnfinishedStatus => Get("SetupUnfinishedStatus");

    /// <summary>Setup couldn't finish</summary>
    public static string SetupUnfinishedTitle => Get("SetupUnfinishedTitle");

    /// <summary>MdPipe couldn't finish its first-time setup. {0} The first run needs internet to downlo...</summary>
    public static string SetupUnfinishedBody => Get("SetupUnfinishedBody");

    /// <summary>Couldn't prepare MarkItDown.</summary>
    public static string PrepareFailedStatus => Get("PrepareFailedStatus");

    /// <summary>Error preparing MdPipe</summary>
    public static string PrepareFailedTitle => Get("PrepareFailedTitle");

    /// <summary>Couldn't finish setup.</summary>
    public static string SetupFailedStatus => Get("SetupFailedStatus");

    /// <summary>MdPipe couldn't finish setting up. {0}</summary>
    public static string SetupFailedBody => Get("SetupFailedBody");

    /// <summary>An unexpected error occurred: {0}</summary>
    public static string UnexpectedErrorBody => Get("UnexpectedErrorBody");

    /// <summary>Pending</summary>
    public static string StatePending => Get("StatePending");

    /// <summary>Converting…</summary>
    public static string StateConverting => Get("StateConverting");

    /// <summary>Converting… {0} of {1} pages</summary>
    public static string StateConvertingPages => Get("StateConvertingPages");

    /// <summary>Converted</summary>
    public static string StateConverted => Get("StateConverted");

    /// <summary>Error: {0}</summary>
    public static string StateError => Get("StateError");

    /// <summary>Skipped</summary>
    public static string StateSkipped => Get("StateSkipped");

    /// <summary>Choose the files to convert</summary>
    public static string ChooseFilesTitle => Get("ChooseFilesTitle");

    /// <summary>Supported documents</summary>
    public static string SupportedDocuments => Get("SupportedDocuments");

    /// <summary>All files</summary>
    public static string AllFiles => Get("AllFiles");

    /// <summary>Choose where to save the Markdown files</summary>
    public static string ChooseOutputTitle => Get("ChooseOutputTitle");

    /// <summary>About MdPipe</summary>
    public static string AboutTitle => Get("AboutTitle");

    /// <summary>DEVELOPED BY</summary>
    public static string DevelopedBy => Get("DevelopedBy");

    /// <summary>Web</summary>
    public static string Web => Get("Web");

    /// <summary>Email</summary>
    public static string Email => Get("Email");

    /// <summary>Project</summary>
    public static string Project => Get("Project");

    /// <summary>Close</summary>
    public static string Close => Get("Close");

    /// <summary>Version {0}</summary>
    public static string VersionLabel => Get("VersionLabel");

    /// <summary>MdPipe is an independent, unofficial project. It is not affiliated with or sponsored by...</summary>
    public static string Disclaimer => Get("Disclaimer");

    /// <summary>What MdPipe can convert</summary>
    public static string FormatsTitle => Get("FormatsTitle");

    /// <summary>Read from MarkItDown {0}, the engine installed on this computer.</summary>
    public static string FormatsFromEngine => Get("FormatsFromEngine");

    /// <summary>The formats MdPipe ships knowing about. Once it finishes setting itself up, this list c...</summary>
    public static string FormatsFromBundle => Get("FormatsFromBundle");

    /// <summary>{0} formats.</summary>
    public static string FormatsCount => Get("FormatsCount");

    /// <summary>Dragging a file in converts it whatever its extension, so this list only limits what ge...</summary>
    public static string FormatsNote => Get("FormatsNote");

    /// <summary>What's new</summary>
    public static string WhatsNew => Get("WhatsNew");

    /// <summary>What's new in MdPipe</summary>
    public static string WhatsNewTitle => Get("WhatsNewTitle");



    /// <summary>MMMM d, yyyy (a date format, not text)</summary>
    public static string ReleaseDateFormat => Get("ReleaseDateFormat");

    /// <summary>Options</summary>
    public static string Options => Get("Options");

    /// <summary>Private</summary>
    public static string ModePrivate => Get("ModePrivate");

    /// <summary>Connected: {0}</summary>
    public static string ModeConnected => Get("ModeConnected");

    /// <summary>Nothing leaves your computer: the converter has no network.</summary>
    public static string ModePrivateTip => Get("ModePrivateTip");

    /// <summary>Some options use the internet. Choose Private in Options to turn them all off.</summary>
    public static string ModeConnectedTip => Get("ModeConnectedTip");

    /// <summary>web pages</summary>
    public static string FeatureWeb => Get("FeatureWeb");

    /// <summary>images with Ollama</summary>
    public static string FeatureOllama => Get("FeatureOllama");

    /// <summary>images with OpenAI</summary>
    public static string FeatureOpenAi => Get("FeatureOpenAi");

    /// <summary>documents with Azure</summary>
    public static string FeatureAzure => Get("FeatureAzure");

    /// <summary>Paste a web address</summary>
    public static string WebAddressHint => Get("WebAddressHint");

    /// <summary>Add</summary>
    public static string AddWebAddress => Get("AddWebAddress");

    /// <summary>That isn't a web address. It has to start with http:// or https://.</summary>
    public static string NotAWebAddress => Get("NotAWebAddress");

    /// <summary>MdPipe options</summary>
    public static string OptionsTitle => Get("OptionsTitle");

    /// <summary>Nothing leaves your computer. The converter has no network at all.</summary>
    public static string ModePrivateText => Get("ModePrivateText");

    /// <summary>Turn on only what you want. Each option says what leaves your computer and where it goes.</summary>
    public static string ModeConnectedText => Get("ModeConnectedText");

    /// <summary>Convert web pages and YouTube videos</summary>
    public static string OptWeb => Get("OptWeb");

    /// <summary>Paste an address in the main window and MdPipe downloads the page.</summary>
    public static string OptWebDetail => Get("OptWebDetail");

    /// <summary>Doesn't upload your files</summary>
    public static string TagNoUpload => Get("TagNoUpload");

    /// <summary>Free</summary>
    public static string TagFree => Get("TagFree");

    /// <summary>Read images and scanned PDFs</summary>
    public static string OptImages => Get("OptImages");

    /// <summary>A vision model reads the text in pictures, photos of documents and scans.</summary>
    public static string OptImagesDetail => Get("OptImagesDetail");

    /// <summary>On this computer, with Ollama</summary>
    public static string ProviderOllama => Get("ProviderOllama");

    /// <summary>Needs Ollama running and a vision model, such as qwen2.5vl.</summary>
    public static string ProviderOllamaDetail => Get("ProviderOllamaDetail");

    /// <summary>Stays on your computer</summary>
    public static string TagStaysHere => Get("TagStaysHere");

    /// <summary>OpenAI, or a service with the same API</summary>
    public static string ProviderOpenAi => Get("ProviderOpenAi");

    /// <summary>Uploads the images to that service</summary>
    public static string TagUploadsImages => Get("TagUploadsImages");

    /// <summary>May cost money</summary>
    public static string TagMayCost => Get("TagMayCost");

    /// <summary>Azure Document Intelligence</summary>
    public static string ProviderAzure => Get("ProviderAzure");

    /// <summary>Uploads whole documents to your Azure</summary>
    public static string TagUploadsDocuments => Get("TagUploadsDocuments");

    /// <summary>Address</summary>
    public static string FieldAddress => Get("FieldAddress");

    /// <summary>Model</summary>
    public static string FieldModel => Get("FieldModel");

    /// <summary>Key</summary>
    public static string FieldKey => Get("FieldKey");

    /// <summary>Saved. Leave it empty to keep it.</summary>
    public static string KeySaved => Get("KeySaved");

    /// <summary>Keys are saved encrypted, for your Windows account only.</summary>
    public static string KeyStoredNote => Get("KeyStoredNote");

    /// <summary>Look for new versions at start-up</summary>
    public static string OptUpdates => Get("OptUpdates");

    /// <summary>Downloads a small file from GitHub. Untick it and MdPipe never connects on its own.</summary>
    public static string OptUpdatesDetail => Get("OptUpdatesDetail");

    /// <summary>Save</summary>
    public static string Save => Get("Save");

    /// <summary>Write the name of the Ollama model.</summary>
    public static string NeedsOllamaModel => Get("NeedsOllamaModel");

    /// <summary>Write the key and the model, or choose another way of reading images.</summary>
    public static string NeedsOpenAiKey => Get("NeedsOpenAiKey");

    /// <summary>Write the address and the key of your Azure resource.</summary>
    public static string NeedsAzure => Get("NeedsAzure");

    /// <summary>The address has to start with http:// or https://.</summary>
    public static string NeedsAddress => Get("NeedsAddress");

    /// <summary>The address has to start with https://, or your key and your files would travel unencrypted.</summary>
    public static string NeedsHttps => Get("NeedsHttps");

    /// <summary>Downloading what the options need…</summary>
    public static string InstallingFeatures => Get("InstallingFeatures");

    /// <summary>Options saved</summary>
    public static string OptionsSaved => Get("OptionsSaved");

    /// <summary>Couldn't download what the options need</summary>
    public static string FeaturesFailedTitle => Get("FeaturesFailedTitle");

    /// <summary>The options are saved, but what they need couldn't be downloaded. Check your connection an</summary>
    public static string FeaturesFailedBody => Get("FeaturesFailedBody");

    /// <summary>Connected</summary>
    public static string ModeConnectedLabel => Get("ModeConnectedLabel");

    /// <summary>Language</summary>
    public static string LanguageTip => Get("LanguageTip");
}
