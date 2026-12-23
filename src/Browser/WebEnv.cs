using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ArtCore.Browser.Core;
using CefSharp;

namespace ArtCore.Browser
{
    /// <summary>The ad blocker's rules (shared by all tabs, rebuilt in the background) and the scripts pages get.</summary>
    public static class WebEnv
    {
        static volatile FilterEngine _filters = FilterEngine.Build(new[] { BuiltInFilters.Text });
        public static FilterEngine Filters => _filters;
        public static string GenericScript { get; private set; } = "";
        public static event Action? FiltersChanged;
        static int _buildNo;

        public static void RebuildFilters()
        {
            var s = App.Settings;
            int no = Interlocked.Increment(ref _buildNo);
            var allowed = s.AdBlockAllowSites.ToArray();
            var custom = FilterLists.LoadCustomRules();
            var ui = System.Windows.Application.Current.Dispatcher;
            Task.Run(() =>
            {
                var engine = FilterLists.BuildFromCache(s, custom);
                var script = engine.DocumentStartScript(allowed);
                ui.BeginInvoke(new Action(() =>
                {
                    if (no != _buildNo) return;
                    _filters = engine;
                    GenericScript = script;
                    if (!MemTest.Old) MemoryCare.Soon();
                    FiltersChanged?.Invoke();
                }));
            });
        }

        public static async Task<List<string>> UpdateFiltersAsync(bool force)
        {
            var errors = await FilterLists.UpdateAsync(App.Settings, force, CancellationToken.None);
            App.SaveSettings();
            RebuildFilters();
            return errors;
        }

        /// <summary>Element hiding for one frame: the rules of this site. The generic style is a string of a megabyte: it is sent as it is (GenericScript),
        /// joined to this it was made anew for every frame of every page (3.2.3).</summary>
        public static bool Hides(string frameUrl) =>
            App.Settings.AdBlock && !UrlInput.IsInternal(frameUrl) && !App.Settings.IsAdBlockAllowed(UrlInput.HostOf(frameUrl));

        public static string HidingScript(string frameUrl)
        {
            var s = App.Settings;
            if (!s.AdBlock || UrlInput.IsInternal(frameUrl) || s.IsAdBlockAllowed(UrlInput.HostOf(frameUrl))) return "";
            var css = FilterEngine.Css(Filters.SpecificSelectors(frameUrl));
            if (DomainUtil.IsSubdomainOf(UrlInput.HostOf(frameUrl), "youtube.com")) css += YouTubeAdSkipper.Css + "\n";
            var site = css.Length == 0 ? "" :
                "(function(c){function a(){var s=document.createElement('style');s.setAttribute('data-artcore','adblock-site');s.textContent=c;" +
                "(document.head||document.documentElement).appendChild(s);}if(document.documentElement)a();else document.addEventListener('readystatechange',a,{once:true});})(" +
                JsonSerializer.Serialize(css) + ");";
            var yt = DomainUtil.IsSubdomainOf(UrlInput.HostOf(frameUrl), "youtube.com") ? YouTubeAdSkipper.Script : "";
            return MemTest.Old ? GenericScript + site + yt : site + yt;
        }


        // ------------------------------------------------------------------ 2.3

        /// <summary>Is the site shown dark? The site's own choice, otherwise the global switch.</summary>
        public static bool DarkFor(string host)
        {
            var d = App.Sites.Find(host)?.DarkMode ?? "";
            return d == "on" || (d != "off" && App.Settings.DarkSites);
        }

        /// <summary>Dark colors for a light site (inverted, pictures and video turned back); sites already dark are left alone.</summary>
        public static string DarkScript(bool on) =>
            "(function(on){var id='acb-dark';var e=document.getElementById(id);if(!on){if(e)e.remove();return;}" +
            "function dark(el){try{var m=getComputedStyle(el).backgroundColor.match(/[\\d.]+/g);if(!m||m.length<3||(m.length>3&&+m[3]===0))return null;" +
            "return 0.299*m[0]+0.587*m[1]+0.114*m[2]<110;}catch(x){return null;}}" +
            "function apply(){if(document.getElementById(id))return;var b=document.body&&dark(document.body),h=dark(document.documentElement);" +
            "if(b===true||(b===null&&h===true))return;var s=document.createElement('style');s.id=id;" +
            "s.textContent='html{scrollbar-color:#6e6e6e #1f1f1f!important;filter:invert(.9) hue-rotate(180deg)!important;background:#fff!important}" +
            "img:not([src*=\".svg\"]),video,canvas,iframe,embed,object,svg image,[style*=\"background-image\"]{filter:invert(1) hue-rotate(180deg)!important}';" +
            "(document.head||document.documentElement).appendChild(s);}" +
            "if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',apply);else apply();})(" + (on ? "true" : "false") + ");";

        /// <summary>Mouse gestures: the right button held and moved; the strokes (L R U D) go to the browser, the menu doesn't open then.</summary>
        /// <summary>Split screen: the half clicked becomes the active tab.</summary>
        public const string FocusScript =
            "(function(){if(window.__acbFocus)return;window.__acbFocus=1;" +
            "window.addEventListener('mousedown',function(){try{CefSharp.PostMessage(JSON.stringify({type:'acb-focus'}));}catch(e){}},true);})();";

        public const string GestureScript =
            "(function(){if(window.__acbGest)return;window.__acbGest=1;var on=false,x=0,y=0,g='',used=false;" +
            "addEventListener('mousedown',function(e){if(e.button===2){on=true;x=e.clientX;y=e.clientY;g='';used=false;}},true);" +
            "addEventListener('mousemove',function(e){if(!on||!(e.buttons&2))return;var dx=e.clientX-x,dy=e.clientY-y;if(Math.abs(dx)<32&&Math.abs(dy)<32)return;" +
            "var d=Math.abs(dx)>Math.abs(dy)?(dx>0?'R':'L'):(dy>0?'D':'U');if(g.slice(-1)!==d)g+=d;x=e.clientX;y=e.clientY;},true);" +
            "addEventListener('mouseup',function(e){if(e.button!==2||!on)return;on=false;if(g.length&&g.length<4){used=true;" +
            "CefSharp.PostMessage(JSON.stringify({type:'acb-gesture',g:g}));}},true);" +
            "addEventListener('contextmenu',function(e){if(used){used=false;e.preventDefault();e.stopPropagation();}},true);})();";

        /// <summary>Fills the form of the focused field with an address profile (by autocomplete, name, label); returns how many fields.</summary>
        public static string AutofillScript(AddressProfile a) =>
            "(function(p){var a=document.activeElement;var root=(a&&a.form)||document;var n=0;" +
            "var map=[['email',/e-?mail|почт/i,'email'],['tel',/phone|tel|телефон|mobile|моб/i,'phone'],['organization',/company|organi[sz]ation|компан|организ/i,'company']," +
            "['street-address|address-line1',/street|address|addr|адрес|улиц/i,'street'],['address-level2',/city|town|город|населен/i,'city']," +
            "['address-level1',/region|state|province|област|регион|край/i,'region'],['postal-code',/zip|postal|postcode|индекс/i,'zip'],['country',/country|стран/i,'country']," +
            "['name',/(^|[^a-z])(full.?name|name|fio|имя|фио)/i,'name']];" +
            "root.querySelectorAll('input,select,textarea').forEach(function(el){var t=(el.type||'').toLowerCase();" +
            "if(el.disabled||el.readOnly||['hidden','password','checkbox','radio','submit','button','file','search'].indexOf(t)>=0)return;" +
            "var ac=(el.getAttribute('autocomplete')||'').toLowerCase();var hint=[el.name,el.id,el.placeholder,el.getAttribute('aria-label')||''," +
            "(el.labels&&el.labels[0]?el.labels[0].textContent:'')].join(' ');var key=null;" +
            "for(var i=0;i<map.length&&!key;i++){if(ac&&map[i][0].split('|').some(function(x){return ac.indexOf(x)>=0;}))key=map[i][2];}" +
            "if(!key){if(t==='email')key='email';else if(t==='tel')key='phone';else for(var j=0;j<map.length&&!key;j++){if(map[j][1].test(hint))key=map[j][2];}}" +
            "if(key==='name'&&/user|login|логин|nick/i.test(hint))key=null;if(!key||!p[key]||(el.value&&el!==a))return;" +
            "var d=Object.getOwnPropertyDescriptor(Object.getPrototypeOf(el),'value');if(d&&d.set)d.set.call(el,p[key]);else el.value=p[key];" +
            "el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('change',{bubbles:true}));n++;});return n;})(" +
            JsonSerializer.Serialize(new { name = a.Name, company = a.Company, email = a.Email, phone = a.Phone, street = a.Street, city = a.City,
                                           region = a.Region, zip = a.Zip, country = a.Country }) + ")";

        /// <summary>A new password into the focused field and the "repeat password" field of the same form.</summary>
        public static string PasswordFillScript(string pw) =>
            "(function(pw){var a=document.activeElement;var root=(a&&a.form)||document;var n=0;" +
            "root.querySelectorAll('input[type=password]').forEach(function(el){var hint=(el.name+' '+el.id+' '+(el.getAttribute('autocomplete')||'')+' '+el.placeholder);" +
            "if(el!==a&&(el.value||!/new|confirm|repeat|again|retype|повтор|подтвер|нов/i.test(hint)))return;" +
            "var d=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value');d.set.call(el,pw);" +
            "el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('change',{bubbles:true}));n++;});return n;})(" +
            JsonSerializer.Serialize(pw) + ")";

        static string ReadUi(string rel)
        {
            try { return System.IO.File.ReadAllText(System.IO.Path.Combine(AppPaths.UiDir, rel.Replace('/', System.IO.Path.DirectorySeparatorChar))); }
            catch (Exception) { return ""; }
        }

        static string? _pageInfo, _readability;

        /// <summary>What the browser wants to know about a page after it loads: its language (or the script of its text), whether it has
        /// an article for the reading view (Mozilla's isProbablyReaderable) and a video.</summary>
        public static string PageInfoScript => _pageInfo ??=
            "(function(){if(window.__acbInfo)return;window.__acbInfo=1;var module;" + ReadUi("vendor/readability/Readability-readerable.js") + "\n" +
            "function info(){try{var lang=(document.documentElement.getAttribute('lang')||'').trim();var script='';" +
            "if(document.body){var tx=(document.body.innerText||'').slice(0,4000);var c=(tx.match(/[\\u0400-\\u04FF]/g)||[]).length,l=(tx.match(/[A-Za-z]/g)||[]).length;" +
            "script=c>l*1.5?'cyr':l>c*1.5?'lat':'';}" +
            "var rd=false;try{rd=typeof isProbablyReaderable==='function'&&isProbablyReaderable(document);}catch(e){}" +
            "var vid=Array.prototype.some.call(document.querySelectorAll('video'),function(v){return v.offsetWidth>=200&&v.offsetHeight>=110&&!!(v.currentSrc||v.src||v.readyState>0);});" +
            "CefSharp.PostMessage(JSON.stringify({type:'acb-page',lang:lang,script:script,reader:!!rd,video:vid}));}catch(e){}}" +
            "setTimeout(info,700);setTimeout(info,4000);})();";

        /// <summary>3.2: the empty view is dark in the dark theme (no white flash), and a page that sets no background of its own kept that dark
        /// ground under black text. Such a page gets white, as in every browser.</summary>
        public const string PaperScript =
            "(function(){function f(){try{var h=document.documentElement,b=document.body;if(!h||!b||!(h instanceof HTMLElement))return;" +
            "function none(e){var s=getComputedStyle(e);return s.backgroundImage==='none'&&/^(transparent|rgba\\(.*, 0\\))$/.test(s.backgroundColor);}" +
            "if(!none(h)||!none(b))return;var c=getComputedStyle(b).color.match(/[\\d.]+/g);" +
            "if(c&&0.299*c[0]+0.587*c[1]+0.114*c[2]<140)h.style.backgroundColor='#fff';}catch(e){}}" +
            "if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',f);else f();addEventListener('load',f);})();";

        static string? _noCodec;

        /// <summary>A video this Chromium can't play (H.264/AAC are not in it): ui\nocodec.js puts a button "Watch in ArtCore Player"
        /// in its place (3.2; 3.1 only had a strip under the toolbar).</summary>
        public static string NoCodecScript() =>
            (_noCodec ??= ReadUi("nocodec.js")) + "(" + JsonSerializer.Serialize(new { title = Loc.T("codec.title"), why = Loc.T("codec.why"), play = Loc.T("codec.play") }) + ");";

        /// <summary>The article of the page as JSON (Mozilla Readability on a copy of the document), "" when there is none.</summary>
        public static string ReaderScript() =>
            "(function(){var module;" + (_readability ??= ReadUi("vendor/readability/Readability.js")) + "\n" +
            "try{var a=new Readability(document.cloneNode(true),{charThreshold:300}).parse();if(!a||!a.content)return '';" +
            "return JSON.stringify({title:a.title||document.title,byline:a.byline||'',site:a.siteName||location.hostname,content:a.content," +
            "lang:a.lang||document.documentElement.lang||'',dir:a.dir||'',length:a.length||0,excerpt:a.excerpt||''});}catch(e){return '';}})()";

        /// <summary>Finds the video for picture in picture: the one playing, otherwise the biggest.</summary>
        public const string PipPickScript =
            "(function(){var vs=Array.prototype.slice.call(document.querySelectorAll('video')).filter(function(v){return v.offsetWidth>0&&v.offsetHeight>0;});" +
            "if(!vs.length)return false;vs.sort(function(a,b){return b.offsetWidth*b.offsetHeight-a.offsetWidth*a.offsetHeight;});" +
            "var v=vs.filter(function(x){return !x.paused;})[0]||vs[0];window.__acbPipVideo=v;return true;})()";

        /// <summary>Runs a script as if the user clicked (full screen, autoplay need that), through the DevTools protocol.</summary>
        public static async Task RunWithUserGesture(CefSharp.IWebBrowser view, string js)
        {
            try
            {
                using (var client = view.GetBrowser().GetDevToolsClient())
                    await client.Runtime.EvaluateAsync(js, userGesture: true);
            }
            catch (Exception)
            {
                try { view.ExecuteScriptAsync(js); } catch (Exception) { }
            }
        }

        /// <summary>The overlay for "select an area": the page reports the rectangle (page coordinates) or w=0 for cancel.</summary>
        public static string CaptureAreaScript(string hint) =>
            "(function(hint){if(window.__acbShot)return;window.__acbShot=1;var o=document.createElement('div');" +
            "o.style.cssText='position:fixed;left:0;top:0;right:0;bottom:0;z-index:2147483647;cursor:crosshair;background:rgba(0,0,0,.28)';" +
            "var b=document.createElement('div');b.style.cssText='position:fixed;border:2px solid #7a3cf0;box-shadow:0 0 0 99999px rgba(0,0,0,.28);display:none;pointer-events:none';" +
            "var h=document.createElement('div');h.textContent=hint;h.style.cssText='position:fixed;left:50%;top:18px;transform:translateX(-50%);background:#1f1f25;color:#fff;" +
            "font:13px Segoe UI,sans-serif;padding:7px 14px;border-radius:8px;pointer-events:none';o.appendChild(b);o.appendChild(h);document.documentElement.appendChild(o);" +
            "var sx=0,sy=0,down=false;function done(r){o.remove();window.__acbShot=0;document.removeEventListener('keydown',key,true);" +
            "setTimeout(function(){CefSharp.PostMessage(JSON.stringify(Object.assign({type:'acb-shot'},r)));},60);}" +
            "function key(e){if(e.key==='Escape'){e.preventDefault();done({x:0,y:0,w:0,h:0});}}document.addEventListener('keydown',key,true);" +
            "o.addEventListener('mousedown',function(e){e.preventDefault();down=true;sx=e.clientX;sy=e.clientY;o.style.background='transparent';h.style.display='none';" +
            "b.style.display='block';b.style.left=sx+'px';b.style.top=sy+'px';b.style.width='0';b.style.height='0';});" +
            "o.addEventListener('mousemove',function(e){if(!down)return;var x=Math.min(sx,e.clientX),y=Math.min(sy,e.clientY);" +
            "b.style.left=x+'px';b.style.top=y+'px';b.style.width=Math.abs(e.clientX-sx)+'px';b.style.height=Math.abs(e.clientY-sy)+'px';});" +
            "o.addEventListener('mouseup',function(e){if(!down)return;down=false;var x=Math.min(sx,e.clientX),y=Math.min(sy,e.clientY),w=Math.abs(e.clientX-sx),hh=Math.abs(e.clientY-sy);" +
            "done(w<5||hh<5?{x:0,y:0,w:0,h:0}:{x:x+window.scrollX,y:y+window.scrollY,w:w,h:hh});});})(" + JsonSerializer.Serialize(hint) + ");";

        /// <summary>Tells the browser when the page plays sound (for the speaker icon on the tab).</summary>
        public const string AudioWatchScript =
            "(function(){if(window.__acbAudio)return;window.__acbAudio=1;var last=null;setInterval(function(){var on=false,paused=false;" +
            "document.querySelectorAll('video,audio').forEach(function(m){if(!m.paused&&!m.muted&&m.volume>0&&m.readyState>2)on=true;" +
            "else if(m.paused&&m.currentTime>1&&!m.ended)paused=true;});var k=on+'|'+paused;" +
            "if(k!==last){last=k;try{CefSharp.PostMessage(JSON.stringify({type:'acb-audio',on:on,paused:paused&&!on}));}catch(e){}}},1000);})();";

        /// <summary>"Hide an element": the element under the mouse is outlined; a click hides it for good (a rule for the site).</summary>
        public static string PickerScript(string hint) =>
            "(function(hint){if(window.__acbPick)return;window.__acbPick=1;var box=document.createElement('div');" +
            "box.style.cssText='position:fixed;z-index:2147483646;pointer-events:none;background:rgba(122,60,240,.18);outline:2px solid #7a3cf0;border-radius:3px;display:none';" +
            "var h=document.createElement('div');h.textContent=hint;h.style.cssText='position:fixed;left:50%;top:18px;transform:translateX(-50%);z-index:2147483647;background:#1f1f25;color:#fff;" +
            "font:13px Segoe UI,sans-serif;padding:7px 14px;border-radius:8px;pointer-events:none';document.documentElement.appendChild(box);document.documentElement.appendChild(h);" +
            "var cur=null;function esc(s){return window.CSS&&CSS.escape?CSS.escape(s):s.replace(/[^\\w-]/g,'\\\\$&');}" +
            "function sel(e){var parts=[];while(e&&e.nodeType===1&&e!==document.documentElement&&parts.length<5){if(e.id&&!/\\d{3,}/.test(e.id)){parts.unshift('#'+esc(e.id));break;}" +
            "var p=e.tagName.toLowerCase();var cls=Array.prototype.filter.call(e.classList,function(c){return !/\\d{3,}|^(active|show|open|hover|focus)$/.test(c);}).slice(0,2);" +
            "if(cls.length)p+='.'+cls.map(esc).join('.');var par=e.parentElement;if(par){var same=Array.prototype.filter.call(par.children,function(x){return x.tagName===e.tagName;});" +
            "if(same.length>1&&!cls.length)p+=':nth-of-type('+(same.indexOf(e)+1)+')';}parts.unshift(p);e=par;}return parts.join(' > ');}" +
            "function move(ev){var e=document.elementFromPoint(ev.clientX,ev.clientY);if(!e||e===box||e===h)return;cur=e;var r=e.getBoundingClientRect();" +
            "box.style.display='block';box.style.left=r.left+'px';box.style.top=r.top+'px';box.style.width=r.width+'px';box.style.height=r.height+'px';}" +
            "function done(s){window.__acbPick=0;box.remove();h.remove();document.removeEventListener('mousemove',move,true);document.removeEventListener('click',click,true);" +
            "document.removeEventListener('keydown',key,true);CefSharp.PostMessage(JSON.stringify({type:'acb-pick',sel:s}));}" +
            "function click(ev){ev.preventDefault();ev.stopPropagation();if(cur){var s=sel(cur);cur.style.setProperty('display','none','important');done(s);}}" +
            "function key(ev){if(ev.key==='Escape'){ev.preventDefault();done('');}}" +
            "document.addEventListener('mousemove',move,true);document.addEventListener('click',click,true);document.addEventListener('keydown',key,true);})(" + JsonSerializer.Serialize(hint) + ")";

        /// <summary>Media keys and the "Now playing" panel: play / pause, next, previous on the page.</summary>
        public static string MediaScript(string cmd) =>
            "(function(c){var ms=Array.prototype.slice.call(document.querySelectorAll('video,audio'));" +
            "var playing=ms.filter(function(m){return !m.paused;})[0];var cand=playing||ms.filter(function(m){return m.currentTime>0;})[0]||ms[0];" +
            "function click(sel){var e=document.querySelector(sel);if(e){e.click();return true;}return false;}" +
            "if(c==='toggle'){if(playing){playing.pause();return 'paused';}if(cand){cand.play();return 'playing';}return '';}" +
            "if(c==='pause'){ms.forEach(function(m){m.pause();});return 'paused';}" +
            "if(c==='next'){if(click('.ytp-next-button')||click('[data-testid=control-button-skip-forward]')||click('button[aria-label*=\"Next\" i]')||click('button[aria-label*=\"Следующ\" i]'))return 'next';" +
            "if(cand){cand.currentTime=Math.min(cand.duration||1e9,cand.currentTime+10);return 'seek';}return '';}" +
            "if(c==='prev'){if(click('[data-testid=control-button-skip-back]')||click('button[aria-label*=\"Previous\" i]')||click('button[aria-label*=\"Предыдущ\" i]'))return 'prev';" +
            "if(cand){cand.currentTime=Math.max(0,cand.currentTime-10);return 'seek';}return '';}return '';})(" + JsonSerializer.Serialize(cmd) + ")";

        /// <summary>Catches a sign-in (form with a password) so the browser can offer to save it.</summary>
        public const string PasswordWatchScript =
            "(function(){if(window.__acbPw)return;window.__acbPw=1;" +
            "function grab(root){var p=(root||document).querySelector('input[type=password]');if(!p||!p.value)return;" +
            "var f=p.form||document;var ins=Array.prototype.slice.call(f.querySelectorAll('input'));var i=ins.indexOf(p);var u='';" +
            "for(var k=i-1;k>=0;k--){var t=(ins[k].type||'text').toLowerCase();if((t==='text'||t==='email'||t==='tel')&&ins[k].value){u=ins[k].value;break;}}" +
            "try{CefSharp.PostMessage(JSON.stringify({type:'acb-pw',user:u,pass:p.value}));}catch(e){}}" +
            "document.addEventListener('submit',function(e){grab(e.target);},true);" +
            "document.addEventListener('click',function(e){var b=e.target.closest&&e.target.closest('button,input[type=submit],[role=button]');" +
            "if(b){var f=b.form||b.closest('form');grab(f||document);}},true);" +
            "document.addEventListener('keydown',function(e){if(e.key==='Enter'&&e.target&&e.target.type==='password')grab(e.target.form||document);},true);})();";

        /// <summary>2.5: the fields of a page tell the browser when they get the cursor (for the list under the field, like Edge),
        /// what is typed, and what is sent (form history, cards); arrows / Enter / Esc work the list while it is open.</summary>
        public const string FieldScript =
            "(function(){if(window.__acbField)return;window.__acbField=1;" +
            "var SKIP=['hidden','checkbox','radio','submit','button','file','image','reset','range','color','date','datetime-local','month','week','time','number'];" +
            "function post(o){try{CefSharp.PostMessage(JSON.stringify(o));}catch(e){}}" +
            "function hint(el){return [el.name,el.id,el.placeholder,el.getAttribute('aria-label')||'',el.labels&&el.labels[0]?el.labels[0].textContent:''].join(' ');}" +
            "function kind(el){var t=(el.type||'text').toLowerCase(),ac=(el.getAttribute('autocomplete')||'').toLowerCase(),h=hint(el);" +
            "if(t==='password'){var f=el.form||document;var n=f.querySelectorAll('input[type=password]').length;" +
            "if(ac.indexOf('new-password')>=0||n>1||/new|confirm|repeat|again|retype|regist|signup|sign-up|повтор|подтвер|нов|придума/i.test(h+' '+(f.action||'')))return 'newpassword';return 'password';}" +
            "if(/cc-number|cardnumber|card-number/.test(ac)||/card.?num|cc.?num|номер.?карт|card number/i.test(h))return 'cc-number';" +
            "if(/cc-name/.test(ac)||/card.?holder|name.?on.?card|cc.?name|владел/i.test(h))return 'cc-name';" +
            "if(/cc-exp-month/.test(ac)||/exp.*month|cc.?month/i.test(h))return 'cc-exp-month';" +
            "if(/cc-exp-year/.test(ac)||/exp.*year|cc.?year/i.test(h))return 'cc-exp-year';" +
            "if(/cc-exp/.test(ac)||/expir|exp.?date|mm.?\\/.?yy|срок/i.test(h))return 'cc-exp';" +
            "if(/cc-csc/.test(ac)||/cvc|cvv|csc|security.?code/i.test(h))return 'cc-csc';" +
            "var f2=el.form||document;var pw=f2.querySelector('input[type=password]');" +
            "if(pw&&(t==='text'||t==='email'||t==='tel')){var ins=Array.prototype.slice.call(f2.querySelectorAll('input'));if(ins.indexOf(el)<ins.indexOf(pw))return 'user';}" +
            "if(ac==='username'||/^(login|username|user)$/i.test(el.name||''))return 'user';" +
            "if(t==='email'||/email/.test(ac))return 'email';if(t==='tel'||/^tel/.test(ac))return 'phone';" +
            "if(t==='search')return 'search';return 'text';}" +
            "function keyOf(el){return [(el.getAttribute('autocomplete')||''),el.name||'',el.id||''];}" +
            "function ok(el){if(!el||!el.tagName)return false;var tg=el.tagName.toLowerCase();if(tg!=='input'&&tg!=='textarea')return false;" +
            "if(tg==='textarea')return false;return SKIP.indexOf((el.type||'text').toLowerCase())<0&&!el.disabled&&!el.readOnly;}" +
            "function tell(el,why){var r=el.getBoundingClientRect();post({type:'acb-field',why:why,kind:kind(el),key:keyOf(el),value:el.value||''," +
            "x:r.left,y:r.top,w:r.width,h:r.height,dpr:window.devicePixelRatio||1});}" +
            "document.addEventListener('focusin',function(e){if(ok(e.target))tell(e.target,'focus');},true);" +
            "document.addEventListener('mousedown',function(e){if(ok(e.target)&&document.activeElement===e.target)setTimeout(function(){tell(e.target,'click');},0);},true);" +
            "document.addEventListener('input',function(e){if(ok(e.target)&&e.isTrusted)tell(e.target,'input');},true);" +
            "document.addEventListener('focusout',function(e){if(ok(e.target))post({type:'acb-field-blur'});},true);" +
            "window.addEventListener('scroll',function(){if(window.__acbAfOpen)post({type:'acb-field-blur',scroll:1});},true);" +
            "document.addEventListener('keydown',function(e){if(!window.__acbAfOpen||!ok(e.target))return;" +
            "if(['ArrowDown','ArrowUp','Enter','Escape','Tab','Delete'].indexOf(e.key)<0)return;" +
            "if(e.key==='Delete'&&!e.shiftKey)return;if(e.key!=='Tab'){e.preventDefault();e.stopPropagation();}" +
            "post({type:'acb-field-key',key:e.key});},true);" +
            // what is sent: form history and cards
            "function sent(root){var fields=[],card={};(root||document).querySelectorAll('input').forEach(function(el){if(!ok(el)||!el.value)return;var k=kind(el);" +
            "if(k.indexOf('cc-')===0){if(k!=='cc-csc')card[k]=el.value;return;}if(k==='password'||k==='newpassword')return;" +
            "fields.push({key:keyOf(el),value:el.value});});if(fields.length||card['cc-number'])post({type:'acb-form',fields:fields,card:card});}" +
            "document.addEventListener('submit',function(e){sent(e.target);},true);" +
            "document.addEventListener('click',function(e){var b=e.target.closest&&e.target.closest('button,input[type=submit]');if(b){var f=b.form||b.closest('form');if(f)sent(f);}},true);" +
            "document.addEventListener('keydown',function(e){if(e.key==='Enter'&&ok(e.target)&&!window.__acbAfOpen&&e.target.form)sent(e.target.form);},true);})();";

        /// <summary>One value into the focused field (a form history entry).</summary>
        public static string SetFocusedScript(string value) =>
            "(function(v){var el=document.activeElement;if(!el||!('value' in el))return;var d=Object.getOwnPropertyDescriptor(Object.getPrototypeOf(el),'value');" +
            "if(d&&d.set)d.set.call(el,v);else el.value=v;el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('change',{bubbles:true}));})(" +
            JsonSerializer.Serialize(value) + ")";

        /// <summary>A login into the form of the focused field: the name before the password field, the password itself.</summary>
        public static string FillLoginHereScript(string user, string pass) =>
            "(function(u,p){var a=document.activeElement;var f=(a&&a.form)||document;var pw=f.querySelector('input[type=password]');" +
            "function set(el,v){var d=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value');d.set.call(el,v);" +
            "el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('change',{bubbles:true}));}" +
            "if(a&&a.type!=='password'&&u)set(a,u);" +
            "if(pw){var ins=Array.prototype.slice.call(f.querySelectorAll('input'));var i=ins.indexOf(pw);" +
            "if(!(a&&a.type!=='password'))for(var k=i-1;k>=0;k--){var t=(ins[k].type||'text').toLowerCase();if(t==='text'||t==='email'||t==='tel'){if(u)set(ins[k],u);break;}}" +
            "set(pw,p);}})(" + JsonSerializer.Serialize(user) + "," + JsonSerializer.Serialize(pass) + ");";

        /// <summary>A card into the card fields of the form (number, name, expiry; never the security code).</summary>
        public static string CardFillScript(string number, string name, int month, int year) =>
            "(function(c){var a=document.activeElement;var f=(a&&a.form)||document;" +
            "function hint(el){return [el.name,el.id,el.placeholder,el.getAttribute('aria-label')||''].join(' ');}" +
            "function set(el,v){if(el.tagName==='SELECT'){for(var i=0;i<el.options.length;i++){var o=el.options[i];if(o.value==v||o.text==v||(+o.value===+v&&v!=='')){el.selectedIndex=i;break;}}}" +
            "else{var d=Object.getOwnPropertyDescriptor(Object.getPrototypeOf(el),'value');if(d&&d.set)d.set.call(el,v);else el.value=v;}" +
            "el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('change',{bubbles:true}));}" +
            "f.querySelectorAll('input,select').forEach(function(el){var ac=(el.getAttribute('autocomplete')||'').toLowerCase(),h=hint(el);" +
            "if(/cc-number/.test(ac)||/card.?num|cc.?num|номер.?карт/i.test(h))set(el,c.number);" +
            "else if(/cc-name/.test(ac)||/card.?holder|name.?on.?card|cc.?name|владел/i.test(h))set(el,c.name);" +
            "else if(/cc-exp-month/.test(ac)||/exp.*month|cc.?month/i.test(h))set(el,el.tagName==='SELECT'?String(c.month):c.mm);" +
            "else if(/cc-exp-year/.test(ac)||/exp.*year|cc.?year/i.test(h)){var y=String(c.year);set(el,el.tagName==='SELECT'?y:((el.maxLength===2)?y.slice(2):y));}" +
            "else if(/cc-exp/.test(ac)||/expir|exp.?date|срок/i.test(h))set(el,c.mm+'/'+String(c.year).slice(2));});})(" +
            JsonSerializer.Serialize(new { number, name, month, year, mm = month.ToString("00") }) + ")";

        /// <summary>Fills a saved login into the sign-in form of the page.</summary>
        public static string FillScript(string user, string pass) =>
            "(function(u,p){var pw=document.querySelector('input[type=password]');if(!pw||pw.value)return;" +
            "function set(el,v){var d=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value');d.set.call(el,v);" +
            "el.dispatchEvent(new Event('input',{bubbles:true}));el.dispatchEvent(new Event('change',{bubbles:true}));}" +
            "var f=pw.form||document;var ins=Array.prototype.slice.call(f.querySelectorAll('input'));var i=ins.indexOf(pw);" +
            "for(var k=i-1;k>=0;k--){var t=(ins[k].type||'text').toLowerCase();if(t==='text'||t==='email'||t==='tel'){if(!ins[k].value&&u)set(ins[k],u);break;}}" +
            "set(pw,p);})(" + JsonSerializer.Serialize(user) + "," + JsonSerializer.Serialize(pass) + ");";
    }
}
