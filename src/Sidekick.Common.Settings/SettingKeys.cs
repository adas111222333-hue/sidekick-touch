namespace Sidekick.Common.Settings;

public static class SettingKeys
{
    public const string Version = nameof(Version);

    public const string OpenHomeOnLaunch = nameof(OpenHomeOnLaunch);
    public const string SilentStart = nameof(SilentStart);
    public const string Zoom = nameof(Zoom);

    // Cloudflare settings
    public const string CloudflareUserAgent = nameof(CloudflareUserAgent);

    public const string LanguageParser = nameof(LanguageParser);
    public const string LanguageUi = nameof(LanguageUi);
    public const string LeagueId = nameof(LeagueId);
    public const string LeaguesHash = nameof(LeaguesHash);

    public const string KeyClose = nameof(KeyClose);
    public const string KeyFindItems = nameof(KeyFindItems);
    public const string KeyOpenPriceCheck = nameof(KeyOpenPriceCheck);
    public const string KeyOpenWiki = nameof(KeyOpenWiki);
    public const string KeyOpenInCraftOfExile = nameof(KeyOpenInCraftOfExile);

    public const string MouseWheelNavigateStash = nameof(MouseWheelNavigateStash);
    public const string MouseWheelNavigateStashReverse = nameof(MouseWheelNavigateStashReverse);

    public const string EscapeClosesOverlays = nameof(EscapeClosesOverlays);
    public const string RetainClipboard = nameof(RetainClipboard);
    public const string ChatCommands = nameof(ChatCommands);
    public const string PreferredWiki = nameof(PreferredWiki);
    public const string RegexHotkeys = nameof(RegexHotkeys);

    public const string OverlayCloseWithMouse = nameof(OverlayCloseWithMouse);

    public const string PriceCheckPredictionEnabled = nameof(PriceCheckPredictionEnabled);
    public const string PriceCheckCompactMode = nameof(PriceCheckCompactMode);

    public const string SaveWindowPositions = nameof(SaveWindowPositions);

    /// <summary>
    /// Whether a message about what to do next for the build makes a sound.
    /// </summary>
    public const string NoticeSoundBuild = nameof(NoticeSoundBuild);

    /// <summary>
    /// Whether a message about the area makes a sound.
    /// </summary>
    public const string NoticeSoundArea = nameof(NoticeSoundArea);

    /// <summary>
    /// Whether a deal or a buyer makes a sound.
    /// </summary>
    public const string NoticeSoundMoney = nameof(NoticeSoundMoney);

    /// <summary>
    /// Whether it makes a sound when something the player waits for is done.
    /// </summary>
    public const string NoticeSoundDone = nameof(NoticeSoundDone);

    /// <summary>
    /// How loud these sounds are, from 0 to 100.
    /// </summary>
    public const string NoticeVolume = nameof(NoticeVolume);

    public const string WealthItemTotalMinimum = nameof(WealthItemTotalMinimum);
}
