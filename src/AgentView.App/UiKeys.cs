namespace AgentView.App;

/// <summary>
/// strings.ko.json keys introduced by the UI (I5). Until the data owner adds them, UiText shows the key itself.
/// Existing keys used directly elsewhere: state.*, null.name, currency.format, onboarding.*, ui.sort.*, save.notice.*,
/// install.*, tx.* and the other ReasonKey values, char.*.name, furniture.*.name, item.*.name, cheer.not_working.
/// </summary>
internal static class UiKeys
{
    /// <summary>"{folder} · {state}".</summary>
    public const string OverlayFormat = "ui.overlay.format";

    /// <summary>"{name} {line}" (null character with the overlay on).</summary>
    public const string OverlayNullFormat = "ui.overlay.null_format";

    /// <summary>"+{count}" overflow badge.</summary>
    public const string BandOverflow = "ui.band.overflow";

    /// <summary>"{day}일차".</summary>
    public const string HudGameDay = "ui.hud.game_day";

    /// <summary>Tray and HUD entries.</summary>
    public const string TrayShop = "ui.tray.shop";

    /// <summary>Dorm entry.</summary>
    public const string TrayDorm = "ui.tray.dorm";

    /// <summary>Recruit entry.</summary>
    public const string TrayRecruit = "ui.tray.recruit";

    /// <summary>Settings entry.</summary>
    public const string TraySettings = "ui.tray.settings";

    /// <summary>About (credits) entry.</summary>
    public const string TrayAbout = "ui.tray.about";

    /// <summary>Hide band.</summary>
    public const string TrayHideBand = "ui.tray.hide_band";

    /// <summary>Show band.</summary>
    public const string TrayShowBand = "ui.tray.show_band";

    /// <summary>Exit.</summary>
    public const string TrayExit = "ui.tray.exit";

    /// <summary>Tray tooltip.</summary>
    public const string TrayTooltip = "ui.tray.tooltip";

    /// <summary>"{char} {unit}호기 · {state}".</summary>
    public const string TrayNotice = "ui.tray.notice";

    /// <summary>Unit menu: snack.</summary>
    public const string MenuSnack = "ui.menu.snack";

    /// <summary>Unit menu: rename.</summary>
    public const string MenuRename = "ui.menu.rename";

    /// <summary>Unit menu: favorite.</summary>
    public const string MenuFavorite = "ui.menu.favorite";

    /// <summary>Unit menu: pet.</summary>
    public const string MenuPet = "ui.menu.pet";

    /// <summary>Unit menu: gift.</summary>
    public const string MenuGift = "ui.menu.gift";

    /// <summary>Unit menu: cheer.</summary>
    public const string MenuCheer = "ui.menu.cheer";

    /// <summary>"애정 {stage}단계".</summary>
    public const string MenuAffection = "ui.menu.affection";

    /// <summary>"MAX".</summary>
    public const string MenuAffectionMax = "ui.menu.affection_max";

    /// <summary>"선물할 물건이 없어요."</summary>
    public const string MenuGiftNone = "ui.menu.gift_none";

    /// <summary>"{name} ({count})" gift list row for a snack item.</summary>
    public const string MenuGiftItem = "ui.menu.gift_item";

    /// <summary>Common buttons.</summary>
    public const string CommonOk = "ui.common.ok";

    /// <summary>Cancel.</summary>
    public const string CommonCancel = "ui.common.cancel";

    /// <summary>Done (command succeeded).</summary>
    public const string CommonDone = "ui.common.done";

    /// <summary>Rename dialog title.</summary>
    public const string RenameTitle = "ui.rename.title";

    /// <summary>Notice dialog title.</summary>
    public const string NoticeTitle = "ui.notice.title";

    /// <summary>Onboarding window title.</summary>
    public const string OnboardingTitle = "ui.onboarding.title";

    /// <summary>Next.</summary>
    public const string OnboardingNext = "ui.onboarding.next";

    /// <summary>Back.</summary>
    public const string OnboardingBack = "ui.onboarding.back";

    /// <summary>Finish.</summary>
    public const string OnboardingFinish = "ui.onboarding.finish";

    /// <summary>Install page heading.</summary>
    public const string OnboardingInstallTitle = "ui.onboarding.install_title";

    /// <summary>Install page explanation.</summary>
    public const string OnboardingInstallBody = "ui.onboarding.install_body";

    /// <summary>Consent button.</summary>
    public const string OnboardingInstallButton = "ui.onboarding.install_button";

    /// <summary>Installing progress text.</summary>
    public const string OnboardingInstalling = "ui.onboarding.installing";

    /// <summary>Install succeeded.</summary>
    public const string OnboardingInstallOk = "ui.onboarding.install_ok";

    /// <summary>Retry button.</summary>
    public const string OnboardingInstallRetry = "ui.onboarding.install_retry";

    /// <summary>"백업 파일: {path}" + do-not-share notice.</summary>
    public const string OnboardingBackupNotice = "ui.onboarding.backup_notice";

    /// <summary>Credits page heading.</summary>
    public const string OnboardingCreditsTitle = "ui.onboarding.credits_title";

    /// <summary>Install guide title.</summary>
    public const string GuideTitle = "ui.install_guide.title";

    /// <summary>Install guide explanation.</summary>
    public const string GuideBody = "ui.install_guide.body";

    /// <summary>Install guide reinstall button.</summary>
    public const string GuideReinstall = "ui.install_guide.reinstall";

    /// <summary>Hook status Ok (R11).</summary>
    public const string HookStatusOk = "ui.hook_status.ok";

    /// <summary>Hook status SettingsUnreadable (R11).</summary>
    public const string HookStatusSettingsUnreadable = "ui.hook_status.settings_unreadable";

    /// <summary>Hook status Disabled (R11).</summary>
    public const string HookStatusDisabled = "ui.hook_status.disabled";

    /// <summary>Hook status NotInstalled (R11).</summary>
    public const string HookStatusNotInstalled = "ui.hook_status.not_installed";

    /// <summary>Hook status Partial (R11).</summary>
    public const string HookStatusPartial = "ui.hook_status.partial";

    /// <summary>Hook status ExeMissing (R11).</summary>
    public const string HookStatusExeMissing = "ui.hook_status.exe_missing";

    /// <summary>Hook status EventsDirUnwritable (R11).</summary>
    public const string HookStatusEventsDirUnwritable = "ui.hook_status.events_dir_unwritable";

    /// <summary>Hook status SelftestFailed (R11).</summary>
    public const string HookStatusSelftestFailed = "ui.hook_status.selftest_failed";

    /// <summary>Settings title.</summary>
    public const string SettingsTitle = "ui.settings.title";

    /// <summary>General tab.</summary>
    public const string SettingsTabGeneral = "ui.settings.tab_general";

    /// <summary>Hooks tab.</summary>
    public const string SettingsTabHooks = "ui.settings.tab_hooks";

    /// <summary>About tab.</summary>
    public const string SettingsTabAbout = "ui.settings.tab_about";

    /// <summary>Sort label.</summary>
    public const string SettingsSort = "ui.settings.sort";

    /// <summary>Auto start checkbox.</summary>
    public const string SettingsAutostart = "ui.settings.autostart";

    /// <summary>"훅 상태: {status}".</summary>
    public const string SettingsHookStatus = "ui.settings.hook_status";

    /// <summary>Uninstall hooks button.</summary>
    public const string SettingsUninstall = "ui.settings.uninstall";

    /// <summary>Reinstall hooks button.</summary>
    public const string SettingsReinstall = "ui.settings.reinstall";

    /// <summary>Remove hooks before deleting the app notice (F16).</summary>
    public const string SettingsUninstallNotice = "ui.settings.uninstall_notice";

    /// <summary>Data override location notice (F20).</summary>
    public const string SettingsDataOverrideNotice = "ui.settings.data_override_notice";

    /// <summary>"문제 {count}건 보기" tray entry.</summary>
    public const string TrayIssues = "ui.tray.issues";

    /// <summary>Question before exiting with an unsaved state.</summary>
    public const string ExitSaveFailedConfirm = "ui.exit.save_failed_confirm";

    /// <summary>Exit anyway button.</summary>
    public const string ExitAnyway = "ui.exit.anyway";

    /// <summary>App issue list heading (info tab).</summary>
    public const string IssueListTitle = "ui.issue.list_title";

    /// <summary>No app issues.</summary>
    public const string IssueNone = "ui.issue.none";

    /// <summary>Mark of a resolved issue.</summary>
    public const string IssueResolved = "ui.issue.resolved";

    /// <summary>Open the log folder button.</summary>
    public const string IssueOpenLog = "ui.issue.open_log";

    /// <summary>An issue action did not work.</summary>
    public const string IssueActionFailed = "ui.issue.action_failed";

    /// <summary>Sessions started before the hook install are not seen (F16).</summary>
    public const string IssuePreInstallHint = "ui.issue.pre_install_hint";

    /// <summary>Shop title.</summary>
    public const string ShopTitle = "ui.shop.title";

    /// <summary>Furniture tab.</summary>
    public const string ShopTabFurniture = "ui.shop.tab_furniture";

    /// <summary>Snack tab.</summary>
    public const string ShopTabItems = "ui.shop.tab_items";

    /// <summary>Storage tab.</summary>
    public const string ShopTabStorage = "ui.shop.tab_storage";

    /// <summary>Dorm tab.</summary>
    public const string ShopTabDorm = "ui.shop.tab_dorm";

    /// <summary>Recruit tab.</summary>
    public const string ShopTabRecruit = "ui.shop.tab_recruit";

    /// <summary>Buy button.</summary>
    public const string ShopBuy = "ui.shop.buy";

    /// <summary>"보유 {count}개".</summary>
    public const string ShopStock = "ui.shop.stock";

    /// <summary>Place button.</summary>
    public const string ShopPlace = "ui.shop.place";

    /// <summary>Store (unplace) button.</summary>
    public const string ShopUnplace = "ui.shop.unplace";

    /// <summary>"바닥 {index}".</summary>
    public const string ShopSlotFloor = "ui.shop.slot_floor";

    /// <summary>"벽 {index}".</summary>
    public const string ShopSlotWall = "ui.shop.slot_wall";

    /// <summary>"보관 중".</summary>
    public const string ShopInStorage = "ui.shop.in_storage";

    /// <summary>"현재 {grade}등급".</summary>
    public const string ShopDormGrade = "ui.shop.dorm_grade";

    /// <summary>"{grade}등급으로 업그레이드".</summary>
    public const string ShopDormUpgrade = "ui.shop.dorm_upgrade";

    /// <summary>"{grade}등급 공사 중".</summary>
    public const string ShopDormInProgress = "ui.shop.dorm_in_progress";

    /// <summary>Recruit without a pick.</summary>
    public const string ShopRecruit = "ui.shop.recruit";

    /// <summary>Recruit this character.</summary>
    public const string ShopRecruitPick = "ui.shop.recruit_pick";

    /// <summary>Default data broken: cannot start.</summary>
    public const string ErrorDataDefaultInvalid = "ui.error.data_default_invalid";
}
