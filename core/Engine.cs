using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LibGit2Sharp;
using static Ritmo.Data;

namespace Ritmo
{
    public static class Engine
    {
        static readonly Regex Marker = new Regex(@"^chore\(([a-z]+)\): (?:automated example|exemplo automático) \[ritmo:(\d{4}-\d\d-\d\d):(\d+)\]$");
        static readonly Regex Old = new Regex(@"^chore\((python|c|java|cpp|csharp)\): daily input (\d{4}-\d\d-\d\d) \[daily-code:(\d{2})\]$");
        static string Canon(string path)
        {
            Need(!string.IsNullOrWhiteSpace(path) && Regex.IsMatch(path, @"^[A-Za-z]:[\\/]"), Data.L("Choose a local folder using its full path.", "Escolha uma pasta local com caminho completo."));
            var dir = new DirectoryInfo(Path.GetFullPath(path));
            Need(dir.Parent != null && dir.Exists && new DriveInfo(dir.Root.FullName).DriveType != DriveType.Network,
                Data.L("Choose an existing local folder.", "Escolha uma pasta local existente."));
            for (var p = dir; p != null; p = p.Parent) NoLink(p.FullName);
            return dir.FullName.TrimEnd('\\','/');
        }
        static void NoLink(string path)
        {
            try { Need((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0, Data.L("Links and junctions are not supported. Check ", "Links e junções não são aceitos. Confira ") + path); }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
        static Repository Open(string path)
        {
            string dir = Canon(path);
            var git = Path.Combine(dir, ".git");
            NoLink(git);
            Need(Directory.Exists(git), Data.L("Select the root of a Git repository or create an empty project.", "Escolha a raiz do seu repositório Git ou crie um projeto vazio."));
            var repo = new Repository(dir);
            try
            {
                Need(!repo.Info.IsBare && string.Equals(Canon(repo.Info.WorkingDirectory), dir, StringComparison.OrdinalIgnoreCase),
                    Data.L("Choose the root of a standard Git repository.", "A pasta precisa ser a raiz de um repositório Git comum."));
                Need(!repo.Info.IsHeadDetached, Data.L("Check out a branch before continuing.", "Abra uma branch no projeto antes de continuar."));
                return repo;
            }
            catch { repo.Dispose(); throw; }
        }
        static bool Clean(Repository r) => r.Info.CurrentOperation == CurrentOperation.None &&
            !r.RetrieveStatus(new StatusOptions { IncludeUntracked=true, IncludeIgnored=false, RecurseUntrackedDirs=false }).IsDirty;
        public static Project Inspect(string path)
        {
            using (var repo = Open(path))
            {
                var origin = repo.Network.Remotes["origin"];
                return new Project {
                    path=Canon(path), branch=repo.Head.FriendlyName, clean=Clean(repo),
                    hasOrigin=origin != null, origin=Publisher.Origin(repo),
                    name=repo.Config.Get<string>("user.name")?.Value ?? "",
                    email=repo.Config.Get<string>("user.email")?.Value ?? "",
                    legacy=File.Exists(Path.Combine(repo.Info.Path,"daily-code.log"))
                };
            }
        }
        public static Project Create(string path)
        {
            string dir = Canon(path);
            Need(!Directory.EnumerateFileSystemEntries(dir).Any(), Data.L("Select an empty folder for your new project.", "A pasta precisa estar vazia para criar um projeto."));
            Need(Repository.Discover(dir) == null, Data.L("Choose a folder outside any existing repository.", "Não crie um projeto dentro de outro repositório."));
            Repository.Init(dir);
            using (var repo = Open(dir))
            {
                if (repo.Info.IsHeadUnborn && repo.Head.FriendlyName != "main")
                    File.WriteAllText(Path.Combine(repo.Info.Path,"HEAD"),"ref: refs/heads/main\n",Utf8);
            }
            return Inspect(dir);
        }

        public static void Validate(Plan p, bool save=false)
        {
            p.Validate();
            using (var repo = Open(p.path))
            {
                CheckBranch(repo,p);
                if (p.push)
                {
                    Need(Publisher.Git != null, Data.L("Install Git for Windows to push. Local mode works without it.", "Para enviar, instale o Git para Windows. O modo local funciona sem ele."));
                    Need(Publisher.Valid(p.origin), Data.L("Enter a valid GitHub repository URL.", "Informe um repositório do GitHub válido."));
                    var origin = repo.Network.Remotes["origin"];
                    if (origin == null && save)
                    {
                        Need(p.origin.StartsWith("https://github.com/"), Data.L("Use the GitHub HTTPS URL.", "Use o endereço HTTPS do GitHub."));
                        repo.Network.Remotes.Add("origin", p.origin);
                    }
                    Need(Publisher.Origin(repo) == p.origin, Data.L("The remote changed. Link the project again.", "O destino de envio mudou. Associe o projeto novamente."));
                }
            }
        }

        static void CheckBranch(Repository repo, Plan p)
        {
            Need(!repo.Info.IsHeadDetached && repo.Head.FriendlyName == p.branch,
                Data.L("The branch changed. Switch back to ", "A branch mudou. Volte para ") + p.branch + Data.L(" or link the project again.", " ou selecione o projeto de novo."));
            Need(repo.Info.CurrentOperation == CurrentOperation.None, Data.L("Finish the current Git operation first.", "Conclua a operação Git em andamento antes de executar."));
        }
        static Dictionary<string,HashSet<int>> Existing(Repository repo, string day)
        {
            var found = Languages.ToDictionary(l=>l.id, l=>new HashSet<int>());
            if (repo.Info.IsHeadUnborn) return found;
            foreach (var commit in repo.Commits)
            {
                var subject = commit.MessageShort;
                if (!subject.Contains(day)) continue;
                var m = Marker.Match(subject);
                if (m.Success && found.TryGetValue(m.Groups[1].Value, out var set) && int.TryParse(m.Groups[3].Value,out int n))
                    set.Add(n);
                var legacy = Old.Match(subject);
                if (legacy.Success) found[legacy.Groups[1].Value].Add((int.Parse(legacy.Groups[3].Value)-1)%5+1);
            }
            return found;
        }

        sealed class Change
        {
            public Language language;
            public string full;
            public byte[] before;
            public int previous;
            public int[] slots;
        }
        static Change Prepare(Repository repo, Plan p, Language lang, int[] slots)
        {
            string path = Path.Combine(p.path, lang.Relative);
            string folder = Path.GetDirectoryName(path);
            NoLink(Path.Combine(p.path,".ritmo"));
            NoLink(folder);
            NoLink(path);
            Need(!Directory.Exists(path) && !repo.Ignore.IsPathIgnored(lang.Relative),
                Data.L("Git ignores this file or its location is in use. Check ", "O Git ignora o arquivo ou a pasta está ocupada. Confira ") + lang.Relative);
            var entry = repo.Index[lang.Relative];
            var change = new Change { language=lang, full=path, slots=slots };
            if (File.Exists(path))
            {
                var file = new FileInfo(path);
                Need(entry != null && entry.Mode == Mode.NonExecutableFile && file.Length < 65536 && !entry.AssumeUnchanged,
                    Data.L("An unrelated file already exists at ", "Já existe um arquivo não gerenciado em ") + lang.Relative);
                change.before=File.ReadAllBytes(path);
                change.previous=lang.Previous(change.before);
            }
            else Need(entry == null, Data.L("An example is missing. Check ", "Arquivo de exemplo ausente. Confira ") + lang.Relative);
            return change;
        }
        static void CommitOne(Repository repo, Plan p, Change change, int ordinal, Report result)
        {
            var lang = change.language;
            CheckBranch(repo,p);
            Need(Day == result.day,Data.L("The date changed during the run. Check History.", "A data mudou durante a execução. Confira o histórico."));
            int sample = change.previous % 997 + 1;
            byte[] bytes = lang.Render(sample);
            string folder = Path.GetDirectoryName(change.full);
            NoLink(Path.Combine(p.path, ".ritmo"));
            NoLink(folder);
            NoLink(change.full);
            Directory.CreateDirectory(folder);
            var temp = Path.Combine(folder, Guid.NewGuid().ToString("N")+".tmp");
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    stream.Write(bytes,0,bytes.Length);
                if (change.before == null) File.Move(temp,change.full);
                else
                {
                    Need(File.ReadAllBytes(change.full).SequenceEqual(change.before), Data.L("The example changed during this run.", "O exemplo foi modificado durante a execução."));
                    File.Replace(temp, change.full, null);
                }
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            using (var stream = new MemoryStream(bytes))
            {
                var blob = repo.ObjectDatabase.CreateBlob(stream);
                repo.Index.Add(blob, lang.Relative, Mode.NonExecutableFile);
                var parent = repo.Head.Tip?.Tree;
                var tree = parent == null ? new TreeDefinition() : TreeDefinition.From(parent);
                tree.Add(lang.Relative, blob, Mode.NonExecutableFile);
                Need(repo.Index.WriteToTree().Id == repo.ObjectDatabase.CreateTree(tree).Id,
                     Data.L("The index changed during the run. Review your local changes.", "O índice mudou durante a execução. Revise as alterações locais."));
                repo.Index.Write();
            }
            var author = new Signature(p.name, p.email, DateTimeOffset.Now);
            var subject = $"chore({lang.id}): automated example [ritmo:{result.day}:{ordinal}]";
            repo.Commit(subject + "\n\nAutomatically generated by Ritmo.", author, author, new CommitOptions {AllowEmptyCommit=false});
            change.before = bytes;
            change.previous = sample;
            result.created++;
            result.pending--;
        }

        public static Report Run(Plan p, bool preview=false, bool scheduled=false, Action<Report> progress=null)
        {
            var row = new Report {path=p.path, branch=p.branch,mode=scheduled ? "Scheduled" : "Manual"};
            try
            {
                p.Validate();
                using (var repo = Open(p.path))
                using (var guard = new FileStream(Path.Combine(repo.Info.Path,"daily-code.lock"), FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
                {
                    CheckBranch(repo,p);
                    Need(Clean(repo),Data.L("Commit or stash your local changes before running.", "Há alterações locais. Faça commit ou guarde as alterações antes de executar."));
                    var found = Existing(repo,row.day);
                    var goals = DailyPlan.Counts(p, row.day);
                    row.target = goals.Values.Sum();
                    // A new mix, or switching from fixed to random, must respect today's total.
                    if (p.randomCount) row.existing = found.Values.Sum(v => v.Count);
                    int remaining = Math.Max(0, row.target - row.existing);
                    var changes = new List<Change>();
                    foreach (var lang in Languages)
                    {
                        if (!goals.TryGetValue(lang.id,out int total)) continue;
                        var slots = Enumerable.Range(1,total).Where(i=>!found[lang.id].Contains(i)).Take(remaining).ToArray();
                        if (p.randomCount) remaining -= slots.Length;
                        else row.existing += total-slots.Length;
                        row.pending += slots.Length;
                        if (slots.Length > 0) changes.Add(Prepare(repo,p,lang,slots));
                    }
                    if (preview) return row;
                    foreach (var change in changes)
                        foreach (int index in change.slots)
                        {
                            // Reopen to observe any concurrent changes to the index before writing.
                            using (var current = Open(p.path)) CommitOne(current,p,change,index,row);
                            if (row.created % 10 == 0 || row.pending == 0) progress?.Invoke(row);
                        }
                    using (var updated = Open(p.path))
                    {
                        Need(Clean(updated),Data.L("The project changed during the run. Review your files before pushing.", "O projeto mudou durante a execução. Revise os arquivos antes de enviar."));
                        if (p.push)
                        {
                            row.sync = "pending";
                            CheckBranch(updated,p);
                            Publisher.Send(updated,p);
                            row.sync = "sent";
                        }
                    }
                }
            }
            catch(Exception e) { row.error = e.Message; }
            return row;
        }

        // Only a known, single-file commit can be automatically sent to an existing remote.
        internal static bool Owned(Repository repo, Commit c)
        {
            var m = Marker.Match(c.MessageShort);
            if (!m.Success || !Catalog.TryGetValue(m.Groups[1].Value,out var lang) || c.Parents.Count() > 1) return false;
            var files = repo.Diff.Compare<TreeChanges>(c.Parents.FirstOrDefault()?.Tree,c.Tree);
            if (files.Count != 1 || files.Single().Path != lang.Relative) return false;
            var blob = c[lang.Relative]?.Target as Blob;
            if (blob == null || blob.Size > 65536) return false;
            using (var stream = blob.GetContentStream())
            using (var memory = new MemoryStream())
            {
                stream.CopyTo(memory);
                return lang.Previous(memory.ToArray()) > 0;
            }
        }
    }
}
