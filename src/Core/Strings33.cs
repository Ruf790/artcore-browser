namespace ArtCore.Browser.Core
{
    public static partial class Loc
    {
        /// <summary>3.3: history and tabs between PCs.</summary>
        static void V33()
        {
            Add("set.syncHistory", "Синхронизировать журнал", "Sync history");
            Add("set.syncHistoryHint", "Что удалено из журнала на одном компьютере, удалится и на остальных.",
                "What is removed from the history on one PC is removed on the others too.");
            Add("set.syncHistoryOff", "Журнал этого компьютера не синхронизируется: он очищается при каждом закрытии браузера.",
                "This PC's history is not synced: it is cleared every time the browser closes.");
            Add("set.syncTabs", "Показывать вкладки этого компьютера на остальных", "Show this PC's tabs on the others");
            Add("set.syncTabsHint", "Вкладки других компьютеров видны в меню вкладок.", "The tabs of the other PCs are in the tabs menu.");
            Add("set.syncResultHistory", "Журнал: +{0}, удалено {1}.", "History: +{0}, removed {1}.");
            Add("rt.title", "На других компьютерах", "On your other PCs");
            Add("rt.openAll", "Открыть все вкладки", "Open all tabs");
            Add("rt.opened", "Открыто вкладок: {0}", "Tabs opened: {0}");
        }
    }
}
