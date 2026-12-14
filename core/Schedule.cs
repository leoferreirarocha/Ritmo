using System;
using System.Diagnostics;
using System.Globalization;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.IO;
using System.Xml;
using static Ritmo.Data;

namespace Ritmo
{
    public static class Schedule
    {
        static string User => WindowsIdentity.GetCurrent().User.Value;
        public static string Key => "Ritmo-" + User;
        static dynamic Service()
        {
            dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            s.Connect();
            return s;
        }
        static dynamic Find(dynamic folder, string key)
        {
            try { return folder.GetTask(key); }
            catch (FileNotFoundException) {return null;}
            catch (COMException ex) when ((uint)ex.ErrorCode == 0x80070002) {return null;}
        }
        public static bool Active(Plan p)
        {
            if (!p.daily) return false;
            try
            {
                dynamic task = Find(Service().GetFolder(@"\"),Key);
                return task != null && task.Enabled &&
                    task.Definition.Actions.Item(1).Path == Process.GetCurrentProcess().MainModule.FileName &&
                    Matches(task.Definition.Triggers.Item(1),p);
            }
            catch {return false;}
        }
        static bool Matches(dynamic trigger, Plan p)
        {
            string delay = trigger.RandomDelay;
            int expected = p.randomTime ? DailyPlan.Minute(p.end)-DailyPlan.Minute(p.start) : 0;
            return trigger.StartBoundary.Contains("T" + (p.randomTime ? p.start : p.time) + ":") &&
                (string.IsNullOrEmpty(delay) ? 0 : XmlConvert.ToTimeSpan(delay).TotalMinutes) == expected;
        }
        public static void Set(Plan p,string key,string exe)
        {
            dynamic service=Service();
            dynamic root=service.GetFolder(@"\");
            dynamic old=Find(root,key);
            if (old != null)
                Need(old.Definition.RegistrationInfo.Source == "Ritmo", Data.L("A different task already uses that name.", "Já há outra tarefa com esse nome."));
            if (!p.daily)
            {
                if (old != null) root.DeleteTask(key,0);
                return;
            }
            DailyPlan.Validate(p);
            dynamic job=service.NewTask(0);
            job.RegistrationInfo.Description="Ritmo • daily local examples";
            job.RegistrationInfo.Source="Ritmo";
            job.Principal.UserId=User;
            job.Principal.LogonType=3; // task uses the interactive token, never a password
            job.Principal.RunLevel=0;
            job.Settings.DisallowStartIfOnBatteries=false;
            job.Settings.StopIfGoingOnBatteries=false;
            job.Settings.StartWhenAvailable=true;
            job.Settings.MultipleInstances=2;
            job.Settings.ExecutionTimeLimit="PT2H";
            dynamic trigger=job.Triggers.Create(2);
            var when = DateTime.Today.Add(TimeSpan.ParseExact(p.randomTime ? p.start : p.time,@"hh\:mm",CultureInfo.InvariantCulture));
            if (when <= DateTime.Now) when=when.AddDays(1);
            trigger.StartBoundary=when.ToString("yyyy-MM-dd'T'HH:mm:ss",CultureInfo.InvariantCulture);
            trigger.DaysInterval=1;
            if (p.randomTime && p.start != p.end)
                trigger.RandomDelay = XmlConvert.ToString(TimeSpan.FromMinutes(DailyPlan.Minute(p.end)-DailyPlan.Minute(p.start)));
            trigger.Enabled=true;
            dynamic action=job.Actions.Create(0);
            action.Path=exe;
            action.WorkingDirectory=Path.GetDirectoryName(exe);
            action.Arguments="--daily";
            root.RegisterTaskDefinition(key,job,6,User,null,3,null);
        }
        public static void Apply(Plan p)
        {
            var old = Load();
            Engine.Validate(p,true);
            // Re-registering an unchanged daily trigger can move today's run to tomorrow.
            bool schedule = (p.daily || old.daily) && !(old.daily && p.daily && Active(p));
            string exe = Process.GetCurrentProcess().MainModule.FileName;
            if (schedule)
            {
                try {Set(p,Key,exe);}
                catch(Exception e) {throw new InvalidOperationException(Data.L("Windows Task Scheduler failed. ", "Falha no Agendador do Windows. ") + e.Message);}
            }
            try {Save(p);}
            catch
            {
                if (schedule) Set(old,Key,exe);
                throw;
            }
        }
        public static int Daily()
        {
            try
            {
                var plan = Load();
                if (!DailyPlan.Due(plan,DateTime.Now))
                    return 0;
                var report = Engine.Run(plan,scheduled:true);
                Alerts.OnSuccess(report);
                Log(report);
                return report.error == null ? 0 : 1;
            }
            catch(Exception ex)
            {
                try {Log(new Report {mode="Scheduled",error=ex.Message});} catch(IOException) {}
                return 1;
            }
        }
    }
}
