using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Ritmo;

class WindowTest
{
    static MainWindow win;
    static string repo;
    static int outcome=1;
    static Task<string> Js(string code) => win.View.CoreWebView2.ExecuteScriptAsync(code);
    static async Task Until(string code)
    {
        for (int n=0;n<160;n++)
        {
            if(await Js("!!("+code+")")=="true") return;
            await Task.Delay(100);
        }
        throw new Exception(code+" failed. "+await Js("document.body.innerText"));
    }
    static async Task Shot(string name)
    {
        await Task.Delay(350);
        using(var fs=File.Create(name+".png")) await win.View.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,fs);
    }
    static async void Test(object sender,EventArgs args)
    {
        try
        {
            for (int n=0; n<100 && win.View.CoreWebView2==null; n++) await Task.Delay(100);
            if(win.View.CoreWebView2==null) throw new Exception("WebView2 did not start");
            await Until("document.querySelectorAll('.language').length===5");
            Console.WriteLine(await Js("document.body.innerText"));
            await Shot("first");
            await Js("$('[data-act=link]').click()");
            await Js("$('#path').value="+Data.Json(repo)+"; $('[data-act=new]').click()");
            await Until("plan.path && !modal.open");
            await Js("plan.name='Test';plan.email='tests@example.invalid';actions.home()");
            await Task.Delay(300);
            await Js("$('[data-act=catalog]').click()");
            await Until("document.querySelectorAll('[data-key]').length===20");
            await Shot("chooser");
            await Js("$('[data-key=rust]').click();$('[data-act=apply]').click()");
            await Js("$('[data-lang=rust] [data-act=inc]').click()");
            await Until("total()===27");
            await Js("$('[data-act=save]').click()");
            await Until("!busy && !different()");
            await Js("$('[data-act=run]').click()");
            await Until("$('#modal [data-act=execute]')");
            await Js("$('[data-act=execute]').click()");
            await Until("$('#dialogTitle').textContent==='Routine complete'");
            await Js("$('[data-act=see]').click()");
            await Until("document.body.innerText.includes('27 created')");
            await Shot("history");
            await Js("$('[data-page=settings]').click()");
            await Shot("settings");
            await Js("$('[data-page=routine]').click();$('[data-lang=rust] [data-act=remove]').click();plan.daily=true;active=true;saved=JSON.stringify(plan);render()");
            await Task.Delay(3100);
            await Shot("linked");
            await Js("$('[data-act=ranges]').click();$('[data-act=randomCount]').click();$('[data-act=randomTime]').click()");
            await Until("!$('#timeFields').disabled && !$('#countFields').disabled");
            await Shot("ranges");
            await Js("$('#minimum').value=200;$('[data-act=setRanges]').click()");
            await Until("!$('#modalError').hidden");
            await Js("$('#minimum').value=10;$('#start').value='19:00';$('[data-act=setRanges]').click()");
            await Until("modal.open && !$('#modalError').hidden");
            await Js("$('#start').value='08:00';$('[data-act=setRanges]').click()");
            await Until("plan.randomCount && plan.randomTime && !modal.open");
            await Js("plan.path='C:/Projects/Sandbox';saved=JSON.stringify(plan);render();$('[data-act=theme]').click()");
            await Until("!busy && document.documentElement.dataset.theme==='dark'");
            await Shot("dark");
            await Js("$('[data-act=ranges]').click()");
            await Shot("ranges-dark");
            await Js("$('[data-act=close]').click();$('#lang').value='pt-BR';$('#lang').dispatchEvent(new Event('change',{bubbles:true}))");
            await Until("document.documentElement.lang==='pt-BR' && document.body.innerText.includes('Rotina diária')");
            await Shot("pt");
            await Js("$('[data-page=settings]').click();$('[data-act=notify]').click()");
            await Until("!busy && preferences.notify");
            await Shot("pt-settings");
            Preferences.Initialize();
            if(!Preferences.Current.notify || Preferences.Current.theme!="dark" || Preferences.Current.language!="pt-BR")
                throw new Exception("Preference persistence");
            Console.WriteLine("OK localized UI, persisted appearance, notification opt-in and validated ranges");
            Console.WriteLine("OK window, 20 items, project creation, selection, stepper, save, execute and history");
            outcome=0;
        }
        catch(Exception ex) {Console.Error.WriteLine(ex); }
        finally {win.Close();}
    }
    [STAThread]
    static int Main()
    {
        var dir=Path.Combine(Path.GetTempPath(),"RitmoUI-"+Guid.NewGuid().ToString("N"));
        repo=Path.Combine(dir,"Sandbox");
        Directory.CreateDirectory(repo);
        Data.Home=Path.Combine(dir,"Config");
        var plan=new Plan { randomCount=true,randomTime=true,daily=true };
        var totals=Enumerable.Range(0,365).Select(n=> {
            var day=new DateTime(2026,1,1).AddDays(n).ToString("yyyy-MM-dd");
            var draw=DailyPlan.Counts(plan,day);
            if (Data.Json(draw)!=Data.Json(DailyPlan.Counts(plan,day)) || draw.Values.Min()<1)
                throw new Exception("Inconsistent distribution");
            return draw.Values.Sum();
        }).ToArray();
        if(totals.Min()<10 || totals.Max()>100 || totals.Distinct().Count()<65) throw new Exception("Invalid random distribution");
        plan.minimum=plan.maximum=2;
        if(DailyPlan.Counts(plan,Data.Day).Values.Sum()!=2) throw new Exception("Small count");
        var today=DateTime.Today;
        if(DailyPlan.Due(plan,today.AddHours(7)) || !DailyPlan.Due(plan,today.AddHours(8)) ||
           !DailyPlan.Due(plan,today.AddHours(18)) || DailyPlan.Due(plan,today.AddHours(18).AddMinutes(1)))
           throw new Exception("Wrong range boundary");
        Console.WriteLine("OK 365 daily draws, small targets, repeatability and time limits");
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        win=new MainWindow{ShowInTaskbar=false,Opacity=0};
        win.Shown+=Test;
        Application.Run(win);
        win.Dispose();
        for(int i=0; i<10; ++i)
        {
            try { Directory.Delete(dir,true); break; }
            catch(IOException){ System.Threading.Thread.Sleep(300); }
            catch(UnauthorizedAccessException){ System.Threading.Thread.Sleep(300); }
        }
        if(Directory.Exists(dir)) Console.WriteLine("Test folder "+dir);
        return outcome;
    }
}
