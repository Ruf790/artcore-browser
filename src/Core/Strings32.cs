namespace ArtCore.Browser.Core
{
    public static partial class Loc
    {
        /// <summary>3.2: the finishing release.</summary>
        static void V32()
        {
            Add("pm.back", "Назад", "Back");
            Add("pm.forward", "Вперёд", "Forward");
            Add("codec.title", "Встроенный Chromium не умеет показывать это видео", "The built-in Chromium can't show this video");
            Add("codec.why", "Нужны кодеки H.264 / AAC — они есть в ArtCore Player.", "It needs the H.264 / AAC codecs, which ArtCore Player has.");
            Add("tm.start", "Запуск: окно через {0} с, первая страница через {1} с", "Start: window after {0} s, first page after {1} s");
        }
    }
}
