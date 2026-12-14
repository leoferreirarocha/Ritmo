using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LibGit2Sharp;
using static Ritmo.Data;

namespace Ritmo
{
    public static class Publisher
    {
        public static string Git => new[] {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Git\cmd\git.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Git\cmd\git.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Git\cmd\git.exe")
        }.FirstOrDefault(File.Exists);
        public static bool Valid(string url) => Regex.IsMatch(url ?? "", @"\A(https://github\.com/|git@github\.com:)[A-Za-z0-9_-]+/[A-Za-z0-9_.-]+/?\z");
        public static string Origin(Repository repo)
        {
            var remote = repo.Network.Remotes["origin"];
            return remote != null && Valid(remote.Url) && remote.Url == remote.PushUrl ? remote.Url : "";
        }

        static string Command(Plan p, string args)
        {
            var info = new ProcessStartInfo(Git, args) {
                WorkingDirectory=p.path, CreateNoWindow=true, UseShellExecute=false,
                RedirectStandardError=true, RedirectStandardOutput=true, RedirectStandardInput=true
            };
            foreach (var variable in new[]{"GIT_DIR","GIT_COMMON_DIR","GIT_WORK_TREE","GIT_INDEX_FILE","GIT_OBJECT_DIRECTORY","GIT_ALTERNATE_OBJECT_DIRECTORIES"})
                info.EnvironmentVariables.Remove(variable);
            info.EnvironmentVariables["GIT_TERMINAL_PROMPT"]="0";
            info.EnvironmentVariables["GCM_INTERACTIVE"]="Never";
            info.EnvironmentVariables["GIT_SSH_COMMAND"]="ssh -o BatchMode=yes";
            string legacy = Path.Combine(p.path, @".automation\gh-config");
            if (Directory.Exists(legacy) && File.Exists(Path.Combine(p.path,@".git\daily-code.log")))
                info.EnvironmentVariables["GH_CONFIG_DIR"]=legacy;
            using (var process = Process.Start(info))
            {
                process.StandardInput.Close();
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(60000))
                {
                    try { process.Kill(); } catch (InvalidOperationException) { }
                    throw new TimeoutException(Data.L("The push timed out. Check your connection and try again.", "O envio demorou demais. Confira a conexão e tente novamente."));
                }
                if (process.ExitCode == 0) return stdout.Result.Trim();
                string error = stderr.Result;
                if (Regex.IsMatch(error,"denied|Authentication|credentials|terminal prompts|not found", RegexOptions.IgnoreCase))
                    throw new InvalidOperationException(Data.L("Check the repository and your Git credentials. Your commits are safe locally.", "Confira o repositório e o login do Git no Windows. Os commits estão no computador."));
                throw new InvalidOperationException(Data.L("Push pending. Check your connection, permissions and GitHub branch. Commits are saved locally.", "Envio pendente. Confira a internet, as permissões e a branch no GitHub. Os commits continuam locais."));
            }
        }

        public static void CheckRange(Repository repo, Commit tip, string remoteSha)
        {
            var current = tip;
            while (current != null && current.Sha != remoteSha)
            {
                Need(Engine.Owned(repo,current),
                    Data.L("Unrelated commits or diverging branches detected. Sync the branch manually.", "O envio incluiria commits externos ao Ritmo ou há divergência. Sincronize a branch manualmente."));
                current=current.Parents.FirstOrDefault();
            }
            Need(current != null || string.IsNullOrEmpty(remoteSha), Data.L("Histories diverged. Sync the project manually.", "Históricos divergentes. Sincronize o projeto manualmente."));
        }
        public static void Send(Repository repo, Plan p)
        {
            Need(Git != null, Data.L("Install Git for Windows to push.", "Para enviar, instale o Git para Windows."));
            Need(Valid(p.origin) && Origin(repo) == p.origin, Data.L("Check the GitHub connection in Settings.", "Confira a conexão com o GitHub nas configurações."));
            Need(Regex.IsMatch(p.branch,@"\A[A-Za-z0-9_./-]+\z"),Data.L("Push this branch manually using Git.", "Use o Git para enviar essa branch manualmente."));
            Need(repo.Config.Get<bool>("remote.origin.mirror")?.Value != true, Data.L("Pushing to a mirror is not supported.", "O envio para um espelho não é permitido."));
            string url = Command(p,"remote get-url --push --all origin");
            Need(url == p.origin,Data.L("The push destination changed. Check origin.", "O destino de envio mudou. Confira o origin."));
            Transfer(repo,p);
        }
        internal static void Transfer(Repository repo,Plan p)
        {
            string target = "refs/heads/" + p.branch;
            var head = repo.Head.Tip;
            Need(head != null,Data.L("No commits to push.", "Nenhum commit para enviar."));
            string line = Command(p,"ls-remote --heads origin " + target);
            string sha = line.Length == 0 ? "" : line.Split('\t')[0];
            CheckRange(repo,head,sha);
            if (sha == head.Sha) return;
            Command(p,"push --no-follow-tags --recurse-submodules=no origin " + head.Sha + ":" + target);
        }
    }
}
