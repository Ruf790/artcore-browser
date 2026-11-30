using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ArtCore.Browser.Core;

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
