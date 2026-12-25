namespace ArtCore.Browser.Core
{
    public static partial class Loc
    {
        /// <summary>2.1: the address bar's edit menu, tab groups, ArtCore Player / Music / Convert, reading view, translation,
        /// screenshots, picture in picture, sync.</summary>
        static void V21()
        {
            Add("edit.undo", "Отменить", "Undo");
            Add("edit.redo", "Повторить", "Redo");
            Add("edit.cut", "Вырезать", "Cut");
            Add("edit.copy", "Копировать", "Copy");
            Add("edit.paste", "Вставить", "Paste");
            Add("edit.pasteGo", "Вставить и перейти", "Paste and go");
            Add("edit.pasteSearch", "Вставить и найти", "Paste and search");
            Add("edit.delete", "Удалить", "Delete");
            Add("edit.selectAll", "Выделить всё", "Select all");

            Add("grp.newGroup", "Добавить вкладку в новую группу", "Add tab to new group");
            Add("grp.addTo", "В группу «{0}»", "To group \"{0}\"");
            Add("grp.remove", "Убрать из группы", "Remove from group");
            Add("grp.unnamed", "Группа без названия", "Unnamed group");
            Add("grp.name", "Название группы", "Name this group");
            Add("grp.newTab", "Новая вкладка в группе", "New tab in group");
            Add("grp.collapse", "Свернуть группу", "Collapse group");
            Add("grp.expand", "Развернуть группу", "Expand group");
            Add("grp.ungroup", "Разгруппировать", "Ungroup");
            Add("grp.close", "Закрыть группу", "Close group");
            Add("grp.toFav", "Сохранить группу в избранное", "Save group to favorites");
            Add("grp.saved", "Группа сохранена в избранное: {0}", "Group saved to favorites: {0}");
            Add("grp.count", "{0} вкл.", "{0} tabs");
            Add("grp.color.grey", "Серый", "Grey");
            Add("grp.color.blue", "Синий", "Blue");
            Add("grp.color.red", "Красный", "Red");
            Add("grp.color.yellow", "Жёлтый", "Yellow");
            Add("grp.color.green", "Зелёный", "Green");
            Add("grp.color.pink", "Розовый", "Pink");
            Add("grp.color.purple", "Фиолетовый", "Purple");
            Add("grp.color.cyan", "Бирюзовый", "Cyan");
            Add("grp.color.orange", "Оранжевый", "Orange");

            Add("media.tip", "Смотреть в ArtCore Player и другое для видео", "Watch in ArtCore Player and more");
            Add("media.title", "Видео на этой странице", "Video on this page");
            Add("media.player", "Смотреть в ArtCore Player", "Watch in ArtCore Player");
            Add("media.playerHint", "Без рекламы, в выбранном качестве", "No ads, in the quality you choose");
            Add("media.quality", "Качество", "Quality");
            Add("media.best", "Лучшее", "Best");
            Add("media.pip", "Картинка в картинке", "Picture in picture");
            Add("media.pipHint", "Видео поверх всех окон", "The video on top of all windows");
            Add("media.music", "Скачать аудио в ArtCore Music", "Download audio to ArtCore Music");
            Add("media.convert", "Конвертировать в ArtCore Convert", "Convert in ArtCore Convert");
            Add("media.video", "Скачать видео", "Download video");
            Add("media.notInstalled", "{0} не установлен", "{0} isn't installed");
            Add("media.get", "Скачать {0}", "Get {0}");
            Add("media.preparing", "Готовлю видео для ArtCore Player…", "Getting the video ready for ArtCore Player…");
            Add("media.opened", "Видео открыто в ArtCore Player: {0}", "The video is open in ArtCore Player: {0}");
            Add("media.failed", "Не получилось: {0}", "Didn't work: {0}");
            Add("media.noStreams", "yt-dlp не нашёл видео на этой странице", "yt-dlp found no video on this page");
            Add("media.tools", "Скачиваю yt-dlp (нужно один раз)… {0}", "Downloading yt-dlp (needed once)… {0}");
            Add("media.toolsFailed", "Не удалось скачать yt-dlp: {0}", "Couldn't download yt-dlp: {0}");
            Add("media.audioProgress", "Скачиваю аудио: {0}", "Downloading audio: {0}");
            Add("media.videoProgress", "Скачиваю видео: {0}", "Downloading video: {0}");
            Add("media.audioDone", "Аудио добавлено в ArtCore Music: {0}", "Audio added to ArtCore Music: {0}");
            Add("media.saved", "Сохранено: {0}", "Saved: {0}");
            Add("media.toConvert", "Видео открыто в ArtCore Convert: {0}", "The video is open in ArtCore Convert: {0}");
            Add("media.show", "Показать", "Show");
            Add("media.noVideo", "На странице нет видео", "There's no video on this page");
            Add("media.pipPlaceholder", "Видео играет в окне «картинка в картинке». Нажмите здесь, чтобы вернуть его на страницу.",
                "The video plays in the picture-in-picture window. Click here to bring it back to the page.");
            Add("media.pipBack", "Вернуть на страницу", "Back to the page");

            Add("ctx.translate", "Перевести на {0}", "Translate to {0}");

            Add("reader.tip", "Режим чтения (F9)", "Reading view (F9)");
            Add("reader.exitTip", "Выйти из режима чтения (F9)", "Leave reading view (F9)");
            Add("reader.failed", "На этой странице не получилось найти текст статьи", "Couldn't find the article text on this page");
            Add("reader.serif", "С засечками", "Serif");
            Add("reader.sans", "Без засечек", "Sans serif");
            Add("reader.size", "Размер текста", "Text size");
            Add("reader.width", "Ширина колонки", "Column width");
            Add("reader.theme", "Фон", "Page color");
            Add("reader.light", "Светлый", "Light");
            Add("reader.sepia", "Сепия", "Sepia");
            Add("reader.dark", "Тёмный", "Dark");
            Add("reader.original", "Открыть оригинал", "Open the original");
            Add("reader.minutes", "{0} мин чтения", "{0} min read");

            Add("tr.tip", "Перевести страницу", "Translate this page");
            Add("tr.to", "Перевести на", "Translate into");
            Add("tr.go", "Перевести", "Translate");
            Add("tr.original", "Показать оригинал", "Show original");
            Add("tr.done", "Страница переведена на {0}", "This page is translated into {0}");
            Add("tr.offer", "Предлагать перевод страниц на других языках", "Offer to translate pages in other languages");
            Add("tr.hint", "Переводит Google Переводчик: адрес страницы отправляется Google. Страницы, для которых нужен вход, так не переводятся.",
                "Google Translate does the translation: the page address is sent to Google. Pages behind a sign-in can't be translated this way.");
            Add("tr.cant", "Эту страницу нельзя перевести", "This page can't be translated");
            Add("lang.ru", "Русский", "Russian");
            Add("lang.en", "Английский", "English");
            Add("lang.bg", "Болгарский", "Bulgarian");
            Add("lang.uk", "Украинский", "Ukrainian");
            Add("lang.de", "Немецкий", "German");
            Add("lang.fr", "Французский", "French");
            Add("lang.es", "Испанский", "Spanish");
            Add("lang.it", "Итальянский", "Italian");
            Add("lang.pl", "Польский", "Polish");
            Add("lang.tr", "Турецкий", "Turkish");
            Add("lang.pt", "Португальский", "Portuguese");
            Add("lang.zhCN", "Китайский", "Chinese");
            Add("lang.ja", "Японский", "Japanese");
            Add("lang.ko", "Корейский", "Korean");
            Add("lang.ruTo", "русский", "Russian");
            Add("lang.enTo", "английский", "English");

            Add("menu.capture", "Снимок экрана", "Screenshot");
            Add("menu.reader", "Режим чтения", "Reading view");
            Add("menu.translate", "Перевести страницу", "Translate page");
            Add("menu.media", "Видео: ArtCore Player, Music, Convert", "Video: ArtCore Player, Music, Convert");
            Add("cap.visible", "Видимая часть страницы", "Visible part of the page");
            Add("cap.full", "Вся страница целиком", "The whole page");
            Add("cap.area", "Выделить область", "Select an area");
            Add("cap.areaHint", "Выделите область мышью · Esc — отмена", "Drag to select an area · Esc to cancel");
            Add("cap.saved", "Снимок скопирован и сохранён: {0}", "Screenshot copied and saved: {0}");
            Add("cap.open", "Открыть", "Open");
            Add("cap.failed", "Снимок не получился: {0}", "Screenshot failed: {0}");

            Add("settings.artcore", "Программы ArtCore", "ArtCore apps");
            Add("settings.tools", "Чтение, перевод, снимки", "Reading, translation, screenshots");
            Add("settings.sync", "Синхронизация", "Sync");
            Add("set.apps", "ArtCore Player, Music и Convert", "ArtCore Player, Music and Convert");
            Add("set.appsHint", "Видео со страниц открывается в ArtCore Player без рекламы, аудио скачивается в ArtCore Music, видео — в ArtCore Convert для конвертации.",
                "Videos from pages open in ArtCore Player without ads, audio downloads into ArtCore Music, videos go to ArtCore Convert for converting.");
            Add("set.appFound", "установлен", "installed");
            Add("set.appMissing", "не найден", "not found");
            Add("set.appPick", "Указать…", "Choose…");
            Add("set.appGet", "Скачать", "Get");
            Add("set.mediaButton", "Кнопка ArtCore Player в адресной строке на страницах с видео", "ArtCore Player button in the address bar on video pages");
            Add("set.quality", "Качество видео в ArtCore Player", "Video quality in ArtCore Player");
            Add("set.musicFolder", "Папка для скачанного аудио", "Folder for downloaded audio");
            Add("set.ytdlp", "Видео и аудио с сайтов получает yt-dlp: он скачивается при первом использовании и сам обновляется. Для YouTube рядом с ним ставится deno.",
                "yt-dlp gets videos and audio from sites: it is downloaded on first use and updates itself. For YouTube, deno is installed next to it.");
            Add("set.ytdlpState", "yt-dlp: {0}", "yt-dlp: {0}");
            Add("set.ytdlpNone", "ещё не скачан", "not downloaded yet");
            Add("set.ytdlpReady", "скачан", "downloaded");
            Add("set.reader", "Режим чтения", "Reading view");
            Add("set.readerHint", "Кнопка с книгой в адресной строке (F9) показывает статью без рекламы и лишнего. Шрифт, размер и фон меняются там же.",
                "The book button in the address bar (F9) shows the article without ads and clutter. Font, size and page color are set right there.");
            Add("set.translate", "Перевод страниц", "Page translation");
            Add("set.translateTo", "Переводить на", "Translate into");
            Add("set.uiLang", "Язык браузера", "The browser's language");
            Add("set.capture", "Снимки экрана (Ctrl+Shift+S)", "Screenshots (Ctrl+Shift+S)");
            Add("set.captureFolder", "Папка для снимков", "Screenshot folder");
            Add("set.captureHint", "Снимок сразу копируется в буфер обмена и сохраняется в эту папку.", "A screenshot is copied to the clipboard and saved to this folder.");
            Add("set.syncHint", "Избранное, пароли, журнал и открытые вкладки переносятся между компьютерами через общую папку — Dropbox, OneDrive, Google Диск или флешку. Каждый компьютер кладёт туда свой файл, зашифрованный вашей фразой-паролем (AES-256), и забирает изменения других. Фраза на всех компьютерах должна быть одной и той же.",
                "Favorites, passwords, history and open tabs move between PCs through a shared folder — Dropbox, OneDrive, Google Drive or a USB stick. Every PC puts its own file there, encrypted with your passphrase (AES-256), and takes the changes of the others. The passphrase must be the same on all PCs.");
            Add("set.syncFolder", "Папка синхронизации", "Sync folder");
            Add("set.syncPick", "Выбрать папку…", "Choose folder…");
            Add("set.syncKey", "Фраза-пароль", "Passphrase");
            Add("set.syncKeySet", "Фраза задана", "The passphrase is set");
            Add("set.syncKeyNew", "Фраза-пароль, не короче 8 символов", "Passphrase, 8 characters or more");
            Add("set.syncKeyShort", "Фраза слишком короткая", "The passphrase is too short");
            Add("set.syncPasswords", "Синхронизировать и пароли", "Sync passwords too");
            Add("set.syncNow", "Синхронизировать сейчас", "Sync now");
            Add("set.syncOff", "Отключить", "Turn off");
            Add("set.syncLast", "Последняя синхронизация: {0}", "Last sync: {0}");
            Add("set.syncNever", "ещё не было", "not yet");
            Add("set.syncPcs", "Компьютеры в папке: {0}", "PCs in the folder: {0}");
            Add("set.syncWrongKey", "Файл компьютера {0} не открывается этой фразой — там задана другая.", "{0}'s file doesn't open with this passphrase — that PC uses another one.");
            Add("set.syncResult", "Избранное: +{0}, изменено {1}, удалено {2}. Пароли: +{3}, изменено {4}, удалено {5}.",
                "Favorites: +{0}, changed {1}, removed {2}. Passwords: +{3}, changed {4}, removed {5}.");
            Add("set.syncNothing", "Изменений нет", "Nothing new");
            Add("set.syncRunning", "Синхронизирую…", "Syncing…");
            Add("set.syncNoFolder", "Папка недоступна: {0}", "Folder not available: {0}");
        }
    }
}
