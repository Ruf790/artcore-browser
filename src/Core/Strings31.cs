namespace ArtCore.Browser.Core
{
    public static partial class Loc
    {
        /// <summary>3.1: the browser's own downloads (parts at once, continue after a restart, speed limit), screenshot notes,
        /// videos this Chromium can't play.</summary>
        static void V31()
        {
            // downloads
            Add("dl.streams", "потоков: {0}", "{0} streams");
            Add("set.fastTitle", "Ускоренная загрузка", "Faster downloads");
            Add("set.fast", "Качать в несколько потоков и докачивать после перезапуска", "Download in several streams and continue after a restart");
            Add("set.fastHint", "Файл качается частями одновременно. Пауза сохраняет скачанное, даже если закрыть браузер. Если сайт не отдаёт файл частями, загрузка идёт обычным способом.",
                "The file is fetched in parts at once. A pause keeps what was fetched, even when the browser is closed. A site that doesn't give parts is downloaded the usual way.");
            Add("set.threads", "Потоков на файл", "Streams per file");
            Add("set.speedLimit", "Ограничение скорости (0 — без ограничения)", "Speed limit (0 — no limit)");
            Add("set.kbs", "КБ/с", "KB/s");
            Add("set.speedHint", "Одно ограничение на все загрузки сразу — чтобы браузер не забирал весь канал у торрентов и игр.",
                "One limit for all downloads together — so the browser doesn't take the whole line from torrents and games.");

            // screenshot notes
            Add("mk.title", "Пометки на снимке", "Screenshot notes");
            Add("mk.open", "Пометки", "Add notes");
            Add("mk.pen", "Ручка", "Pen");
            Add("mk.marker", "Маркер", "Highlighter");
            Add("mk.arrow", "Стрелка", "Arrow");
            Add("mk.rect", "Рамка (Shift — квадрат)", "Frame (Shift — square)");
            Add("mk.ellipse", "Овал (Shift — круг)", "Oval (Shift — circle)");
            Add("mk.text", "Текст", "Text");
            Add("mk.blur", "Скрыть (размыть квадратами)", "Hide (pixelate)");
            Add("mk.crop", "Обрезать", "Crop");
            Add("mk.thin", "Тонко", "Thin");
            Add("mk.medium", "Средне", "Medium");
            Add("mk.thick", "Толсто", "Thick");
            Add("mk.undo", "Отменить (Ctrl+Z)", "Undo (Ctrl+Z)");
            Add("mk.redo", "Вернуть (Ctrl+Y)", "Redo (Ctrl+Y)");
            Add("mk.clear", "Убрать все пометки", "Remove all notes");
            Add("mk.show", "В папке", "In folder");
            Add("mk.copy", "Копировать", "Copy");
            Add("mk.saveCopy", "Сохранить копией", "Save as copy");
            Add("mk.save", "Сохранить", "Save");
            Add("mk.suffix", "пометки", "notes");
            Add("mk.saved", "Сохранено и скопировано: {0}", "Saved and copied: {0}");
            Add("mk.copied", "Снимок с пометками скопирован", "Screenshot with notes copied");
            Add("mk.noFile", "Снимок не найден", "Screenshot not found");
            Add("mk.cantSave", "Не удалось сохранить: снимок не в папке скриншотов или был перемещён", "Can't save: the picture isn't in the screenshots folder or was moved");

            // videos without a codec
            Add("codec.msg", "Это видео в формате, которого нет во встроенном Chromium (H.264/AAC).", "This video is in a format the built-in Chromium doesn't have (H.264/AAC).");
            Add("codec.play", "Смотреть в ArtCore Player", "Watch in ArtCore Player");
        }
    }
}
