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
        public static Plan Load() => File.Exists(Settings) ? Read<Plan>(File.ReadAllText(Settings)) : new Plan();
        public static void Save(Plan plan)
        {
            Directory.CreateDirectory(Home);
            var tmp = Settings + "." + Guid.NewGuid().ToString("N");
            File.WriteAllText(tmp, Json(plan), Utf8);
            if (File.Exists(Settings)) File.Replace(tmp, Settings, null);
            else File.Move(tmp, Settings);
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

        public void Validate()
        {
            Data.Need(!string.IsNullOrWhiteSpace(path) && !string.IsNullOrEmpty(branch), Data.L("Choose a project folder.", "Escolha uma pasta de projeto."));
            Data.Need(counts != null && counts.Count > 0 && counts.All(k => Data.Catalog.ContainsKey(k.Key)
                     && k.Value >= 1 && k.Value <= 999), Data.L("Enter a value from 1 to 999 for each language.", "Escolha de 1 a 999 commits por linguagem."));
            Data.Need(randomTime || Regex.IsMatch(time ?? "", @"^([01]\d|2[0-3]):[0-5]\d$"), Data.L("Enter a valid time.", "Informe uma hora válida."));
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
