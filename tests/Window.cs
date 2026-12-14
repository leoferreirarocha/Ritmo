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
        throw new Exception(code+" failed. "+await Js("[$('#toast').textContent,plan,saved,busy,document.body.innerText]"));
    }
    static async Task Drag(string from,string to)
    {
        await Js("window.scrollTo(0,0)");
        int x=int.Parse(await Js("Math.round($('[data-lang="+from+"] .dragArea').getBoundingClientRect().left+32)"));
        int y=int.Parse(await Js("Math.round($('[data-lang="+from+"]').getBoundingClientRect().top+35)"));
        int end=int.Parse(await Js("Math.round($('[data-lang="+to+"]').getBoundingClientRect().top+8)"));
        var view=win.View.CoreWebView2;
        await view.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",Data.Json(new {type="mousePressed",x,y,button="left",buttons=1,clickCount=1}));
        await view.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",Data.Json(new {type="mouseMoved",x,y=end,button="left",buttons=1}));
        await Task.Delay(80);
        await view.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",Data.Json(new {type="mouseReleased",x,y=end,button="left",buttons=0,clickCount=1}));
    }
    static async Task Shot(string name)
    {
        await Task.Delay(350);
        using(var fs=File.Create(name+".png")) await win.View.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,fs);
    }
    static async Task CheckNumberEdges()
    {
        // Compare identical digits in the actual inputs and in wider, unclipped inputs.
        await Js(@"(() => {
          const card=$('#volume');
          card.style.cssText='position:fixed;inset:0;z-index:100;width:100%;padding:24px;display:grid;grid-template-columns:repeat(5,1fr);align-content:start;background:#6942eb;border-radius:0;box-shadow:none';
          const digits=Array.from({length:10},(_,d)=>d);
          const block=(size,content)=>'<div class=""metric '+size+'""><strong>'+content+'</strong></div>';
          const field=n=>numberField('example',n,'Example');
          card.innerHTML=digits.map(d=>block('',field(10+d))).join('')+
            digits.map(d=>block('mid',field(10+d)+'–'+field(100+d))).join('')+
            digits.map(d=>block('long',field(1000+d)+'–'+field(19970+d))).join('');
        })()");
        var actual=await CaptureDigits();
        await Js("document.querySelectorAll('.inlineNumber').forEach(i=>i.style.width='calc(100% + 12px)')");
        var reference=await CaptureDigits();
        await Js("render()");
        if(!actual.SequenceEqual(reference))throw new Exception("Clipped number field");
        Console.WriteLine("OK all ten final digits, fixed totals and both ends of short and long ranges");
    }
    static async Task<byte[]> CaptureDigits()
    {
        await Task.Delay(250);
        using(var stream=new MemoryStream())
        {
            await win.View.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
            return stream.ToArray();
        }
    }
    static async void Test(object sender,EventArgs args)
    {
        try
        {
            for (int n=0; n<100 && win.View.CoreWebView2==null; n++) await Task.Delay(100);
            if(win.View.CoreWebView2==null) throw new Exception("WebView2 did not start");
            await Until("document.querySelectorAll('.language').length===5");
            await Shot("first");
            await CheckNumberEdges();
            await Js("$('[data-act=link]').click()");
            await Js("$('#path').value="+Data.Json(repo)+"; $('[data-act=new]').click()");
            await Until("plan.path && !modal.open");
            await Js("plan.name='Test';plan.email='tests@example.invalid';actions.home()");
            await Task.Delay(300);
            await Js("$('[data-act=catalog]').click()");
            await Until("document.querySelectorAll('[data-key]').length===20");
            await Shot("chooser");
            await Js("$('[data-key=rust]').click();$('[data-act=apply]').click()");
            await Js("const plus=$('[data-lang=rust] [data-act=inc]');plus.focus();plus.click();$('[data-act=save]').focus()");
            if(await Js("$('[data-lang=rust] input').value==='2'")!="true")throw new Exception("Unexpected stepper display");
            if(await Js("plan.counts.rust===2")!="true")throw new Exception("Button focus reset the value");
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
            await Js("$('[data-page=routine]').click();$('[data-act=weights]').click()");
            await Until("editingWeights && !plan.randomCount");
            await Js("for(const i of document.querySelectorAll('.counter input')){i.value=i.closest('[data-lang]').dataset.lang==='python'?'3':'1';i.dispatchEvent(new Event('input',{bubbles:true}))}");
            await Until("plan.weights.python===3 && plan.counts.python===10 && total()===27");
            await Js("$('[data-act=weights]').click()");
            await Until("!editingWeights && +$('[data-lang=python] input').value===10");
            string numberTest="window.numberTest=(n,key='Enter')=>{const i=$('[data-number=fixedTotal]');i.focus();i.value=String(n);i.dispatchEvent(new Event('input',{bubbles:true}));i.dispatchEvent(new KeyboardEvent('keydown',{key,bubbles:true}))};";
            await Js(numberTest+"numberTest(16)");
            await Until("plan.counts.python===6 && plan.counts.c===2 && !modal.open && total()===16");
            await Js("numberTest(2);");
            await Until("plan.counts.python===1 && plan.counts.c===1 && plan.counts.java===0");
            await Drag("java","c");
            await Until("plan.order[1]==='java' && plan.counts.java===1 && plan.counts.c===0");
            await Drag("c","java");
            await Until("plan.order[1]==='c' && plan.counts.java===0 && plan.counts.c===1");
            await Js("$('[data-lang=java]').dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowUp',altKey:true,bubbles:true}))");
            await Until("plan.order[1]==='java' && plan.counts.java===1 && plan.counts.c===0");
            await Js("numberTest(16);");
            await Until("plan.counts.python===6 && plan.weights.python===3");
            await Js("numberTest(40,'Escape')");
            await Until("total()===16 && plan.counts.python===6 && !modal.open");
            await Js("$('[data-act=save]').click()");
            await Until("!busy && !different() && plan.order[1]==='java' && plan.weights.python===3");
            await Js("location.reload()");
            await Task.Delay(800);
            await Until("plan?.weights.python===3 && plan.order[1]==='java' && plan.counts.python===6 && total()===16 && !different()");
            await Js(numberTest+"numberTest(17)");
            await Until("plan.counts.python===7 && plan.weights.python===3");
            await Js("location.reload()");
            await Task.Delay(800);
            await Until("plan?.fixedTotal===17 && different() && plan.order[1]==='java'");
            await Js("$('[data-act=swapMix]').click()");
            await Until("!different() && total()===16");
            await Js("$('[data-act=swapMix]').click()");
            await Until("total()===17 && different()");
            await Js("const c=$('.clock'),i=$('#time');window.fits=()=>i.offsetHeight<=c.clientHeight && i.offsetWidth<c.clientWidth;");
            await Until("fits()");
            await Js("$('[data-act=ranges]').click();$('[data-act=randomCount]').click();$('[data-act=setRanges]').click()");
            await Until("plan.randomCount && !modal.open");
            await Js("const more=$('[data-lang=java] [data-act=inc]');more.focus();more.click();$('[data-act=save]').focus();$('[data-act=save]').click()");
            await Until("!busy && !different() && plan.weights.java===2 && plan.weights.python===3");
            await Js("location.reload()");
            await Task.Delay(800);
            await Until("plan?.randomCount && !different() && plan.weights.java===2 && +$('[data-lang=java] input').value===2 && plan.order[1]==='java'");
            await Js("plan.randomCount=false;render()");
            Console.WriteLine("OK inline input, priority, weight persistence, restart, draft, clock");
            await Js("plan.fixedTotal=null;plan.weights={...plan.counts};plan.order=catalog.map(l=>l.id).filter(id=>plan.order.includes(id));render()");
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
            await Js("const inc=$('[data-lang=python] [data-act=inc]');window.initialWeight=plan.weights.python;inc.focus();inc.click();$('[data-act=save]').focus()");
            await Until("plan.weights.python===window.initialWeight+1");
            await Js("$('[data-lang=python] [data-act=dec]').click()");
            await Until("plan.weights.python===window.initialWeight");
            await Js("plan.path='C:/Projects/Sandbox';saved=JSON.stringify(plan);render();$('[data-act=theme]').click()");
            await Until("!busy && document.documentElement.dataset.theme==='dark'");
            await Shot("dark");
            await Js(numberTest.Replace("[data-number=fixedTotal]", "[data-number=maximum]")+"numberTest(19980)");
            await Until("plan.maximum===19980 && !modal.open");
            await Js("numberTest(200,'Escape')");
            await Until("plan.maximum===19980");
            await Js("numberTest(100);plan.randomCount=false;plan.randomTime=false;render()");
            await Until("$('#time').offsetHeight<=$('.clock').clientHeight");
            await Shot("dark-fixed");
            win.ClientSize=new Size(760,650);
            await Task.Delay(200);
            await Until("$('#time').offsetHeight<=$('.clock').clientHeight && $('.timing').scrollWidth<=$('.timing').clientWidth");
            await Shot("small");
            win.ClientSize=new Size(1210,835);
            await Js("plan.randomCount=true;plan.randomTime=true;render()");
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
