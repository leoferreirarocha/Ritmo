using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("RitmoTests")]

namespace Ritmo
{
    public static class Data
    {
        public static string L(string english, string portuguese) =>
            Preferences.Current.language == "pt-BR" ? portuguese : english;
        public static readonly Encoding Utf8 = new UTF8Encoding(false);
        public static string Home { get; internal set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ritmo");
        public static string Json(object item) => new JavaScriptSerializer().Serialize(item);
        public static T Read<T>(string text) => new JavaScriptSerializer().Deserialize<T>(text);
        public static Stream Asset(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream("Ritmo.ui." + name.Replace('/', '.'));
        public static string Text(string name)
        {
            using (var input = new StreamReader(Asset(name), Utf8)) return input.ReadToEnd();
        }
        public static readonly Language[] Languages = Read<Language[]>(Text("catalog.json"));
        public static readonly Dictionary<string,Language> Catalog = Languages.ToDictionary(l => l.id);
        static string Settings => Path.Combine(Home, "rotina.json");
        static string History => Path.Combine(Home, "historico.jsonl");
        public static Plan Load()
        {
            var p = File.Exists(Settings) ? Read<Plan>(File.ReadAllText(Settings)) : new Plan();
            p.NormalizeMix();
            return p;
        }
        public static void Save(Plan plan)
        {
            Directory.CreateDirectory(Home);
            var tmp = Settings + "." + Guid.NewGuid().ToString("N");
            plan.NormalizeMix();
            var json=Json(plan);
            using (var file = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var bytes = Utf8.GetBytes(json);
                file.Write(bytes,0,bytes.Length);
                file.Flush(true);
            }
            var written=File.ReadAllText(tmp);
            var read=Read<Plan>(written);
            Need(written==json && read.order.SequenceEqual(plan.order) && read.fixedTotal==plan.fixedTotal
                && read.weights.Count==plan.weights.Count && read.counts.Count==plan.counts.Count
                && plan.weights.All(pair=>read.weights[pair.Key]==pair.Value)
                && plan.counts.All(pair=>read.counts[pair.Key]==pair.Value),
                L("Could not verify the routine. The previous settings are intact.", "Falha ao conferir a rotina. Os ajustes anteriores foram preservados."));
            if (File.Exists(Settings)) File.Replace(tmp, Settings, Path.Combine(Home,"rotina.previous.json"));
            else File.Move(tmp, Settings);
            Need(File.ReadAllText(Settings)==json,L("Save could not be verified.","Não foi possível verificar a gravação."));
        }
        static string DraftFile => Path.Combine(Home, "routine.draft.json");
        static string Revision()
        {
            using(var hash=System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(Settings)));
        }
        // The scheduler only reads rotina.json. Drafts never carry a new path, identity,
        // push setting or enable/disable switch, and expire when the saved file changes.
        public static object ReadDraft()
        {
            if(!File.Exists(Settings) || !File.Exists(DraftFile)) return null;
            try
            {
                var draft=Read<Dictionary<string,object>>(File.ReadAllText(DraftFile));
                if(draft!=null && draft.TryGetValue("revision",out var hash) &&
                    (string)hash==Revision() && draft.TryGetValue("mix",out var mix)) return mix;
            }
            catch(ArgumentException) {}
            return null;
        }

        public static void SaveDraft(Plan p)
        {
            if(!File.Exists(Settings)) return;
            var original=Load();
            if(original.path!=p.path || original.branch!=p.branch) return;
            p.NormalizeMix();
            var mix=new { p.counts, p.order, p.weights, p.fixedTotal, p.time, p.randomTime, p.start,
                p.end, p.randomCount, p.minimum, p.maximum };
            string tmp=DraftFile+".tmp";
            File.WriteAllText(tmp,Json(new {revision=Revision(),mix}),Utf8);
            if(File.Exists(DraftFile)) File.Replace(tmp,DraftFile,null);
            else File.Move(tmp,DraftFile);
        }
        public static void Log(Report row)
        {
            Directory.CreateDirectory(Home);
            File.AppendAllText(History, Json(row) + Environment.NewLine, Utf8);
        }
        public static IEnumerable<Report> Recent()
        {
            if (!File.Exists(History)) return Array.Empty<Report>();
            var rows = new List<Report>();
            foreach (string line in File.ReadLines(History).Reverse().Take(100))
            {
                try { var r = Read<Report>(line); if (r != null) rows.Add(r); }
                catch (ArgumentException) { }
            }
            return rows;
        }
        public static void Need(bool valid, string error)
        {
            if (!valid) throw new InvalidOperationException(error);
        }
        public static string Day => DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    }

    public class Plan
    {
        public string path { get; set; } = "";
        public string branch { get; set; } = "";
        public string origin { get; set; } = "";
        public string time { get; set; } = "18:00";
        public bool daily { get; set; }
        public bool randomTime { get; set; }
        public string start { get; set; } = "08:00";
        public string end { get; set; } = "18:00";
        public bool randomCount { get; set; }
        public int minimum { get; set; } = 10;
        public int maximum { get; set; } = 100;
        public bool push { get; set; }
        public string name { get; set; } = "";
        public string email { get; set; } = "";
        public Dictionary<string,int> counts { get; set; } = Data.Languages.Take(5).ToDictionary(l => l.id, l => 5);

        // JSON object order is not a preference. Keep an explicit priority list.
        public string[] order { get; set; }
        public Dictionary<string,int> weights { get; set; }
        public int? fixedTotal { get; set; }

        public string[] Selected()
        {
            return (order ?? Array.Empty<string>()).Concat(Data.Languages.Select(l=>l.id))
                .Where(id=>id!=null && Data.Catalog.ContainsKey(id) && counts.ContainsKey(id))
                .Distinct().ToArray();
        }

        public int Weight(string id) =>
            weights!=null && weights.TryGetValue(id,out int value) ? value : Math.Max(1,counts[id]);

        public void NormalizeMix()
        {
            order=Selected();
            // Version 1.1 used the same dictionary for weights and counts.
            if (weights==null) weights=new Dictionary<string,int>();
            foreach(var id in order) weights[id]=Weight(id);
            if (fixedTotal.HasValue && order.Length>0) counts=DailyPlan.Split(this,fixedTotal.Value,true);
        }

        public void Validate()
        {
            Data.Need(!string.IsNullOrWhiteSpace(path) && !string.IsNullOrEmpty(branch), Data.L("Choose a project folder.", "Escolha uma pasta de projeto."));
            Data.Need(counts != null && counts.Count > 0 && counts.All(k => Data.Catalog.ContainsKey(k.Key)
                     && k.Value >= 0 && k.Value <= 999) && counts.Values.Sum()>0, Data.L("Use up to 999 per language and a positive total.", "Use até 999 por linguagem e um total positivo."));
            Data.Need(randomTime || Regex.IsMatch(time ?? "", @"^([01]\d|2[0-3]):[0-5]\d$"), Data.L("Enter a valid time.", "Informe uma hora válida."));
            Data.Need(weights==null || weights.All(k=>Data.Catalog.ContainsKey(k.Key) && k.Value>=1 && k.Value<=999),
                Data.L("Use weights between 1 and 999.","Use pesos de 1 a 999."));
            DailyPlan.Validate(this);
            Data.Need(!string.IsNullOrWhiteSpace(name) && !Regex.IsMatch(name, @"[<>\x00-\x1F]") && name.Length <= 120,
                 Data.L("Enter the author name in Settings.", "Preencha o nome do autor em Configurações."));
            Data.Need(Regex.IsMatch(email ?? "", @"^[^<>\s@]+@[^<>\s@]+$") && email.Length <= 254,
                 Data.L("Check the author email in Settings.", "Confira o e-mail do autor em Configurações."));
        }
    }

    public class Project
    {
        public string path, branch, name, email, origin;
        public bool hasOrigin, clean, legacy;
    }
    public class Report
    {
        public string at = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        public string path, branch, mode, error, day = Data.Day;
        public int created, existing, pending, target;
        public string notification;
        public string sync = "local";
    }
}
