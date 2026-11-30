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

        /// <summary>Element hiding for one frame: the generic style plus the rules of this site.</summary>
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
            return GenericScript + site + yt;
        }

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
            "(function(){if(window.__acbAudio)return;window.__acbAudio=1;var last=null;setInterval(function(){var on=false;" +
            "document.querySelectorAll('video,audio').forEach(function(m){if(!m.paused&&!m.muted&&m.volume>0&&m.readyState>2)on=true;});" +
            "if(on!==last){last=on;try{CefSharp.PostMessage(JSON.stringify({type:'acb-audio',on:on}));}catch(e){}}},1000);})();";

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
