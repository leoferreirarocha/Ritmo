using System;
using System.IO;
using static Ritmo.Data;

namespace Ritmo
{
    public sealed class Preferences
    {
        public string language {get;set;} = "en";
        public string theme {get;set;} = "light";
        public bool notify {get;set;}
        public static Preferences Current { get; private set; } = new Preferences();
        static string FilePath => Path.Combine(Home,"preferences.json");
        public static void Initialize()
        {
            if (!File.Exists(FilePath)) return;
            try { Current = Read<Preferences>(File.ReadAllText(FilePath)) ?? new Preferences(); }
            catch(ArgumentException) { Current=new Preferences(); }
        }
        public void Apply()
        {
            Need((language=="en" || language=="pt-BR") && (theme=="dark" || theme=="light"),
                L("Invalid preferences.","Preferências inválidas."));
            Directory.CreateDirectory(Home);
            var temp = FilePath+"."+Guid.NewGuid().ToString("N");
            File.WriteAllText(temp, Json(this), Utf8);
            if (File.Exists(FilePath)) File.Replace(temp,FilePath,null);
            else File.Move(temp,FilePath);
            Current=this;
        }
    }
}
