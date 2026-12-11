using MdPipe.Core.Models;
using MdPipe.Wpf.Mvvm;
using MdPipe.Wpf.Resources;

namespace MdPipe.Wpf.ViewModels;

/// <summary>
/// The Options window, working on a copy: nothing changes until Save, and Save refuses an option
/// that is switched on with what it needs left empty.
/// </summary>
public sealed class OptionsViewModel : ObservableObject
{
    private bool _connected;
    private bool _web;
    private bool _readImages;
    private ImageReader _provider;
    private string? _error;

    public OptionsViewModel(UserSettings settings)
    {
        _connected = settings.Connected;
        _web = settings.Web;
        _readImages = settings.Images != ImageReader.None;
        _provider = settings.Images == ImageReader.None ? ImageReader.Ollama : settings.Images;
        OllamaUrl = settings.OllamaUrl;
        OllamaModel = settings.OllamaModel;
        OpenAiUrl = settings.OpenAiUrl;
        OpenAiModel = settings.OpenAiModel;
        AzureEndpoint = settings.AzureEndpoint;
        HasOpenAiKey = !string.IsNullOrEmpty(settings.OpenAiKey);
        HasAzureKey = !string.IsNullOrEmpty(settings.AzureKey);
        CheckForUpdates = settings.CheckForUpdates;
    }

    public bool Connected
    {
        get => _connected;
        set
        {
            if (SetProperty(ref _connected, value)) Changed();
        }
    }

    /// <summary>The other half of the switch, for the radio button that says "Private".</summary>
    public bool IsPrivate
    {
        get => !_connected;
        set => Connected = !value;
    }

    public bool Web
    {
        get => _web;
        set => SetProperty(ref _web, value);
    }

    public bool ReadImages
    {
        get => _readImages;
        set
        {
            if (SetProperty(ref _readImages, value)) Changed();
        }
    }

    public bool UseOllama
    {
        get => _provider == ImageReader.Ollama;
        set { if (value) Provider = ImageReader.Ollama; }
    }

    public bool UseOpenAi
    {
        get => _provider == ImageReader.OpenAi;
        set { if (value) Provider = ImageReader.OpenAi; }
    }

    public bool UseAzure
    {
        get => _provider == ImageReader.Azure;
        set { if (value) Provider = ImageReader.Azure; }
    }

    private ImageReader Provider
    {
        set
        {
            if (_provider == value) return;
            _provider = value;
            Changed();
        }
    }

    public string OllamaUrl { get; set; }
    public string OllamaModel { get; set; }
    public string OpenAiUrl { get; set; }
    public string OpenAiModel { get; set; }
    public string AzureEndpoint { get; set; }

    /// <summary>Typed into a password box, which can't bind. Null leaves the saved key as it is.</summary>
    public string? NewOpenAiKey { get; set; }

    public string? NewAzureKey { get; set; }

    public bool HasOpenAiKey { get; }
    public bool HasAzureKey { get; }

    public bool CheckForUpdates { get; set; }

    // What can be touched, so a switched-off part of the window greys out instead of disappearing.
    public bool FeaturesEnabled => _connected;
    public bool ProvidersEnabled => _connected && _readImages;
    public bool OllamaEnabled => ProvidersEnabled && _provider == ImageReader.Ollama;
    public bool OpenAiEnabled => ProvidersEnabled && _provider == ImageReader.OpenAi;
    public bool AzureEnabled => ProvidersEnabled && _provider == ImageReader.Azure;

    public string ModeText => _connected ? Strings.ModeConnectedText : Strings.ModePrivateText;

    public string? Error
    {
        get => _error;
        private set
        {
            if (SetProperty(ref _error, value)) OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => _error is not null;

    /// <summary>Whether Save can go ahead; if not, <see cref="Error"/> says what is missing.</summary>
    public bool CheckBeforeSaving()
    {
        Error = Validate();
        return Error is null;
    }

    /// <summary>
    /// Writes the choices to <paramref name="settings"/>, or says what is missing and leaves them alone.
    /// Settings for a feature that stays off are kept, so turning it back on later finds them filled in.
    /// </summary>
    public bool TryApplyTo(UserSettings settings)
    {
        Error = Validate();
        if (Error is not null) return false;

        settings.Connected = _connected;
        settings.Web = _web;
        settings.Images = _readImages ? _provider : ImageReader.None;
        settings.OllamaUrl = OllamaUrl.Trim();
        settings.OllamaModel = OllamaModel.Trim();
        settings.OpenAiUrl = OpenAiUrl.Trim();
        settings.OpenAiModel = OpenAiModel.Trim();
        settings.AzureEndpoint = AzureEndpoint.Trim();
        if (!string.IsNullOrWhiteSpace(NewOpenAiKey)) settings.OpenAiKey = Secrets.Protect(NewOpenAiKey.Trim());
        if (!string.IsNullOrWhiteSpace(NewAzureKey)) settings.AzureKey = Secrets.Protect(NewAzureKey.Trim());
        settings.CheckForUpdates = CheckForUpdates;
        return true;
    }

    private string? Validate()
    {
        if (!_connected || !_readImages) return null;

        static bool IsAddress(string text) => WorkerOptions.IsWebAddress(text.Trim());

        // A key and the user's files go to these two, so plain http is only fine on this computer.
        // Ollama is left alone: on another machine at home it is usually http, and it takes no key.
        static bool IsEncrypted(string text) =>
            text.Trim().StartsWith("https://", StringComparison.OrdinalIgnoreCase) || WorkerOptions.IsThisComputer(text.Trim());

        return _provider switch
        {
            ImageReader.Ollama when !IsAddress(OllamaUrl) => Strings.NeedsAddress,
            ImageReader.Ollama when string.IsNullOrWhiteSpace(OllamaModel) => Strings.NeedsOllamaModel,
            ImageReader.OpenAi when !IsAddress(OpenAiUrl) => Strings.NeedsAddress,
            ImageReader.OpenAi when !IsEncrypted(OpenAiUrl) => Strings.NeedsHttps,
            ImageReader.OpenAi when string.IsNullOrWhiteSpace(OpenAiModel)
                || (!HasOpenAiKey && string.IsNullOrWhiteSpace(NewOpenAiKey)) => Strings.NeedsOpenAiKey,
            ImageReader.Azure when IsAddress(AzureEndpoint) && !IsEncrypted(AzureEndpoint) => Strings.NeedsHttps,
            ImageReader.Azure when !IsAddress(AzureEndpoint)
                || (!HasAzureKey && string.IsNullOrWhiteSpace(NewAzureKey)) => Strings.NeedsAzure,
            _ => null
        };
    }

    private void Changed()
    {
        Error = null;
        foreach (var name in new[]
                 {
                     nameof(IsPrivate), nameof(Connected), nameof(UseOllama), nameof(UseOpenAi), nameof(UseAzure),
                     nameof(FeaturesEnabled), nameof(ProvidersEnabled), nameof(OllamaEnabled), nameof(OpenAiEnabled),
                     nameof(AzureEnabled), nameof(ModeText)
                 })
            OnPropertyChanged(name);
    }
}
