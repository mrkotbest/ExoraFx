namespace ExoraFx.Api.Localization;

public static class BotKeys
{
    public const string GreetingBody = "greeting.body";
    public const string HelpBody = "help.body";
    public const string UnknownBody = "unknown.body";

    public const string ParseUnknownToken = "parse.unknown_token";
    public const string ParseTooManyCurrencies = "parse.too_many_currencies";
    public const string ParseSameCurrency = "parse.same_currency";
    public const string ParseRateNotLoaded = "parse.rate_not_loaded";
    public const string ParseMarginOutOfRange = "parse.margin_out_of_range";

    public const string ConvertOfficialLabel = "convert.official_label";
    public const string ConvertOurRateLabel = "convert.our_rate_label";
    public const string ConvertMarginLabel = "convert.margin_label";
    public const string ConvertProfitLabel = "convert.profit_label";
    public const string ConvertBankLabel = "convert.bank_label";
    public const string ConvertStaleSuffix = "convert.stale_suffix";
    public const string ConvertOverriddenSuffix = "convert.overridden_suffix";

    public const string WhoamiUserUnknown = "whoami.user_unknown";
    public const string WhoamiRoleAdmin = "whoami.role_admin";
    public const string WhoamiRoleUser = "whoami.role_user";
    public const string WhoamiBody = "whoami.body";

    public const string RatesTitle = "rates.title";
    public const string RatesEmpty = "rates.empty";

    public const string TableNoRate = "table.no_rate";
    public const string TableHeader = "table.header";
    public const string TableColAmount = "table.col_amount";
    public const string TableColResult = "table.col_result";
    public const string TableColProfit = "table.col_profit";

    public const string ScenarioNoRate = "scenario.no_rate";
    public const string ScenarioHeader = "scenario.header";
    public const string ScenarioColMargin = "scenario.col_margin";
    public const string ScenarioColResult = "scenario.col_result";
    public const string ScenarioColProfit = "scenario.col_profit";

    public const string KbRates = "kb.rates";
    public const string KbSettings = "kb.settings";
    public const string KbHelp = "kb.help";
    public const string KbBack = "kb.back";
    public const string KbCustom = "kb.custom";
    public const string KbResetAll = "kb.reset_all";
    public const string KbRefresh = "kb.refresh";
    public const string KbDefault = "kb.default";
    public const string KbDefaultMargin = "kb.default_margin";
    public const string KbDefaultBank = "kb.default_bank";
    public const string KbHistoryPrev = "kb.history_prev";
    public const string KbHistoryNext = "kb.history_next";
    public const string KbHistoryRecordingOn = "kb.history_recording_on";
    public const string KbHistoryRecordingOff = "kb.history_recording_off";
    public const string KbClearHistory = "kb.clear_history";
    public const string KbShowHistory = "kb.show_history";
    public const string KbHistoryStats = "kb.history_stats";
    public const string KbConvertCommit = "kb.convert_commit";
    public const string KbConvertUndo = "kb.convert_undo";
    public const string KbHistoryDelete = "kb.history_delete";
    public const string KbConvertTune = "kb.convert_tune";
    public const string KbConvertCollapse = "kb.convert_collapse";
    public const string KbStatsToday = "kb.stats_today";
    public const string KbStatsWeek = "kb.stats_week";
    public const string KbStatsMonth = "kb.stats_month";
    public const string KbStatsAll = "kb.stats_all";

    public const string CbAck = "cb.ack";
    public const string CbRefreshed = "cb.refreshed";
    public const string CbHistoryCleared = "cb.history_cleared";
    public const string CbHistoryRecordingOn = "cb.history_recording_on";
    public const string CbHistoryRecordingOff = "cb.history_recording_off";

    public const string HistoryStatusOn = "history.status_on";
    public const string HistoryStatusOff = "history.status_off";

    public const string SettingsCurrent = "settings.current";
    public const string SettingsValueDefault = "settings.value_default";
    public const string SettingsResetAll = "settings.reset_all";
    public const string SettingsUseMenu = "settings.use_menu";
    public const string SettingsUserUnknown = "settings.user_unknown";

    public const string SettingsTitleLang = "settings.title_lang";
    public const string SettingsTitleBank = "settings.title_bank";
    public const string SettingsTitleCurrency = "settings.title_currency";
    public const string SettingsTitleMargin = "settings.title_margin";
    public const string SettingsTitleAmount = "settings.title_amount";

    public const string SettingsBtnLang = "settings.btn_lang";
    public const string SettingsBtnMargin = "settings.btn_margin";
    public const string SettingsBtnBank = "settings.btn_bank";
    public const string SettingsBtnCurrency = "settings.btn_currency";
    public const string SettingsBtnAmount = "settings.btn_amount";
    public const string SettingsBtnHistory = "settings.btn_history";
    public const string SettingsBtnBestHintOn = "settings.btn_best_hint_on";
    public const string SettingsBtnBestHintOff = "settings.btn_best_hint_off";

    public const string SettingsTitleHistory = "settings.title_history";

    public const string CbBestHintOn = "cb.best_hint_on";
    public const string CbBestHintOff = "cb.best_hint_off";

    public const string ConvertBestHintBetter = "convert.best_hint_better";
    public const string ConvertBestHintBetterReverse = "convert.best_hint_better_reverse";

    public const string SettingsPromptMargin = "settings.prompt_margin";
    public const string SettingsPromptAmount = "settings.prompt_amount";
    public const string SettingsCustomApplied = "settings.custom_applied";
    public const string SettingsCustomInvalid = "settings.custom_invalid";

    public const string HistoryEmpty = "history.empty";
    public const string HistoryPageHeader = "history.page_header";
    public const string HistoryUserUnknown = "history.user_unknown";

    public const string HistoryStatsHeader = "history.stats_header";
    public const string HistoryStatsCount = "history.stats_count";
    public const string HistoryStatsPeriod = "history.stats_period";
    public const string HistoryStatsBoughtTitle = "history.stats_bought_title";
    public const string HistoryStatsBoughtTitleWithSum = "history.stats_bought_title_sum";
    public const string HistoryStatsSoldTitle = "history.stats_sold_title";
    public const string HistoryStatsSoldTitleWithSum = "history.stats_sold_title_sum";
    public const string HistoryStatsTurnoverRow = "history.stats_turnover_row";
    public const string HistoryStatsTurnoverRowCross = "history.stats_turnover_row_cross";
    public const string HistoryStatsProfit = "history.stats_profit";
    public const string HistoryStatsAvgMargin = "history.stats_avg_margin";
    public const string HistoryStatsTopBank = "history.stats_top_bank";
    public const string HistoryStatsTopCurrency = "history.stats_top_currency";
    public const string HistoryStatsMaxTrade = "history.stats_max_trade";
    public const string HistoryStatsEmpty = "history.stats_empty";
    public const string HistoryStatsPeriodLabel = "history.stats_period_label";

    public const string CbCommitted = "cb.committed";
    public const string CbRecalcFailed = "cb.recalc_failed";
    public const string CbCommitFailed = "cb.commit_failed";
    public const string CbHistoryOff = "cb.history_off";
    public const string CbAlreadyUndone = "cb.already_undone";
    public const string CbUndone = "cb.undone";
    public const string CbEntryDeleted = "cb.entry_deleted";
    public const string CbEntryGone = "cb.entry_gone";
    public const string ConvertCommittedNotice = "convert.committed_notice";
    public const string ConvertUndoneNotice = "convert.undone_notice";

    public const string CbNotFound = "cb.not_found";
}
