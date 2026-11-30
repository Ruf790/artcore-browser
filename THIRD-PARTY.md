# Third-party components

ArtCore Browser is free software under the GNU GPL v3 (see LICENSE). It ships or uses:

- **Chromium Embedded Framework (CEF)** and **Chromium** — © The Chromium Authors / Marshall A. Greenblatt, BSD-style licenses
  (https://bitbucket.org/chromiumembedded/cef, https://www.chromium.org). Chromium's own third-party notices are in its files.
- **CefSharp** — © The CefSharp Authors, BSD license (https://github.com/cefsharp/CefSharp).
- **Bootstrap 5** — © The Bootstrap Authors, MIT license (https://getbootstrap.com).
- **Font Awesome Free 6** — © Fonticons, Inc.: icons CC BY 4.0, fonts SIL OFL 1.1, code MIT (https://fontawesome.com/license/free).
- **Mozilla Readability** (reading view) — © Arc90 Inc, Mozilla, Apache License 2.0 (https://github.com/mozilla/readability);
  ui/vendor/readability/LICENSE.md.
- **qrcode-generator** (QR codes) — © Kazuhiko Arase, MIT license (https://github.com/kazuhikoarase/qrcode-generator).
- **System.Text.Json** and its dependencies — © .NET Foundation, MIT license.
- **Microsoft Visual C++ runtime** (msvcp140.dll, vcruntime140.dll, vcruntime140_1.dll) — redistributable files of Microsoft Visual Studio.
- **Filter lists** downloaded by the ad blocker at run time (not shipped): EasyList and EasyPrivacy (https://easylist.to, also the Fanboy Cookiemonster list when cookie windows are hidden,
  GPL v3 / CC BY-SA 3.0) and AdGuard Russian filter (https://github.com/AdguardTeam/AdguardFilters, GPL v3).
- **yt-dlp** (https://github.com/yt-dlp/yt-dlp, The Unlicense) and **deno** (https://deno.com, MIT) — downloaded from their
  GitHub releases on first use of «Watch in ArtCore Player» / audio and video downloads (not shipped).
- Page translation opens the page through **Google Translate**'s web proxy (translate.goog); the page address goes to Google.

Chromium in ArtCore Browser has no proprietary codecs (H.264 / AAC) and no Widevine DRM: some videos in MP4 and
services with DRM (Netflix, Spotify Web) do not play.
