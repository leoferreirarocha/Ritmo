# Ritmo

**Schedule daily Git examples on Windows.** Pick your languages, set a commit count or range, and choose when the routine runs. Ritmo works offline, uses no AI, and can push to GitHub when you have a connection.

[**Download Ritmo for Windows x64**](https://github.com/leoferreirarocha/Ritmo/releases/latest/download/Ritmo-Windows-x64.zip) · [All releases](https://github.com/leoferreirarocha/Ritmo/releases) · [Troubleshooting](#troubleshooting)

![Ritmo in dark mode with a 10–100 commit range and a daily window from 08:00 to 18:00](docs/ritmo-dark.png)

Ritmo updates small number examples inside `.ritmo/` in the repository you select. Each commit changes one generated example and identifies itself as automated. The activity in this repository includes runs of the app. It does not measure manual development work.

## Install

1. Download **Ritmo-Windows-x64.zip** from [Releases](https://github.com/leoferreirarocha/Ritmo/releases/latest). The source archive is for developers.
2. Right-click the ZIP, choose **Extract All**, then keep the extracted folder in a permanent location outside your target repository.
3. Open **Ritmo.exe**. Leave the DLLs next to it. You can close the app after saving a schedule.

Use **Windows 10 or 11 x64** with [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) or later and the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). If either is missing, install it before going offline. The app includes a local Git library, its interface, icons, fonts and examples. Only GitHub pushes require [Git for Windows](https://gitforwindows.org/), network access and an authenticated account.

## Set up your first routine

1. Click **Choose folder**. Select the root of a trusted Git project you control and click **Link project**. To start fresh, choose an empty folder outside another repository and click **Create in empty folder**. Ritmo initializes the `main` branch.
2. In **Settings**, check your commit name and email. Ritmo reads existing Git settings when available. Changes apply only to this routine. You can use your GitHub private email.
3. Open **Routine → Add**. Select languages, click **Apply selection**, then enter a number or use **+** and **−** on each row. You can also click the large number in the purple **Daily volume** card and type a total.
4. Enable **Schedule** and set the local time. Leave **Push to GitHub** off for offline use. Click **Save routine**.
5. Click **Run now** to preview the number of new and existing commits. Confirm to run, or cancel to leave the project untouched. Check **History** for the result.

You can save one routine per Windows user. **Switch project** keeps your language mix and turns off scheduling and pushing in the new draft. Save to replace the previous routine.

## Edit the mix

- **Set a total.** Click the large number in **Daily volume**. Type a whole number and press **Enter** or click away. **Esc** cancels the edit. The rows and weekly estimate update as you type. Fixed totals allow up to 999 commits per selected language.
- **Set weights.** In fixed mode, click the small number beside **Languages** to show **Weights**. Use the row controls to change the proportions, then click the small number again to see the resulting counts. In random mode the rows already show weights. A weight of 3 gets three times the share of a weight of 1, subject to rounding and limits. Changing the total keeps these weights intact.
- **Set priority.** Drag a language by its name or icon, or focus its row and press **Alt + ↑** or **Alt + ↓**. Ritmo gives leftover commits to the largest fractional shares. The higher row wins a tie. For example, 11 commits at equal weights give the first language 6 and the second 5.
- **Apply your changes.** Click **Save routine**. The scheduler only uses the saved routine. After the first save, edits to the language mix, time and ranges are kept as a separate draft for the same project. Click **Draft ⇄** to see the saved routine and **Active ⇄** or **Paused ⇄** to return. A new save replaces the previous routine and clears the draft.

If the total covers all selected languages, each gets at least one commit. For a smaller total, the highest weights get one each, with ties decided by list order. A zero allocation keeps the language on the list. Editing an individual fixed count switches back to manual counts.

## Random counts and times

Open **Randomize** in the purple **Daily volume** panel. The switches work independently. You can use either one or both.

| Option | Example | Result |
| --- | --- | --- |
| Daily commit count | Minimum 10, maximum 100 | One inclusive daily target for the entire project. The rows show relative weights. |
| Run time | From 08:00 until 18:00 | Windows selects a time inside that local window each day. Both ends must be on the same day. |

Click **Apply**, turn on **Schedule** and click **Save routine**. To return to fixed values, turn the random switches off, apply and save again.

- The daily range accepts whole numbers from 1 to 19,980. Click either end of the range in **Daily volume** to edit it directly. The same weights and tie rules apply to fixed and random totals.
- The draw is repeatable for a given date, computer, project, branch and range. Previewing and retrying use the same draw. Existing automated commits count toward the daily target, even if you reorder languages or change modes. Reducing the target never removes commits.
- A new schedule starts at the next occurrence of the fixed time or window start. Editing weights or priority alone keeps the existing timer. **Run now** is available at any time.

<details>
<summary>See the range controls</summary>

![Daily count and time range controls](docs/randomize.png)

</details>

## GitHub sync

1. Install Git for Windows. Make sure your account can push to the selected branch without a login prompt.
2. In **Settings**, enable **Push to GitHub**. Ritmo reads the existing GitHub `origin` over HTTPS or SSH. If there is none, create an empty repository on GitHub, enter its HTTPS URL and confirm when saving.
3. Click **Save routine**. A successful run pushes only recognized Ritmo commits. The app never force-pushes, rebases or switches branches.

If a push fails, the commits stay on your computer. After reconnecting, use **Run now → Retry push** or wait for the next run. If other commits are pending or histories have diverged, sync manually first. GitHub decides which contributions appear on your profile.

## Appearance and Windows notifications

- Use **EN / PT** to switch between English and Brazilian Portuguese. English is the default. The moon or sun button switches themes.
- Enable **Success notifications** to receive a Windows notification after a successful run. When pushing is enabled, sync must succeed too. Use **Settings → Send a test notification** to verify delivery.
- These preferences save immediately. The first notification registers a **Ritmo Desktop** shortcut in your Start menu.

## Background behavior

Windows Task Scheduler launches `Ritmo.exe --daily` under your account. The scheduled worker exits after the run and never opens the interface. No Ritmo startup app, polling loop or always-on service is required. Closing the window leaves no resident Ritmo process between runs.

Keep the PC on and your Windows account signed in. Windows may run a missed fixed-time task later that day. Ritmo skips expired random windows and never backdates work. To pause, disable **Schedule** and save. Before moving or removing Ritmo, pause it first. After moving it, re-enable scheduling and save from the new folder.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| The app will not open | Extract the whole ZIP and check the two Windows runtime requirements. |
| A run stopped | Open **History**. Commit or stash local changes, finish any pending Git operation and check the selected branch. |
| An example is unrecognized | Review the file in `.ritmo/`. Ritmo stops before overwriting a modified example. |
| Nothing ran | Check **Schedule**, the next start time and your Windows sign-in. Open Task Scheduler and look for the task starting with `Ritmo-`. |
| No notification appeared | Check Windows notification permissions for **Ritmo Desktop**, Do not disturb and the notification center. |
| The repository moved | Update the local Git remote, select **Switch project**, link the folder again and save. |

Use a standard local repository with a real `.git` directory. Linked worktrees, junctions and network drives are unsupported. Local generation uses LibGit2Sharp, so it does not sign commits or run Git commit hooks. Review CI rules and team policies before connecting a shared project. Avoid editing the project during a run.

Configuration, preferences, run history and WebView2 data stay in `%LOCALAPPDATA%\Ritmo`. Ritmo verifies the saved routine in `rotina.json` and keeps the previous version in `rotina.previous.json`. The scheduler ignores `routine.draft.json`. The history screen shows the last 100 runs. Public packages exclude personal settings and credentials.

## Supported languages

Python, C, Java, C++, C#, JavaScript, R, SQL, Rust, PHP, Visual Basic .NET, Scratch 3, Go, MATLAB, Perl, Swift, Fortran, Dart, Assembly (NASM x86-64) and Delphi / Object Pascal. The built-in list follows the [December 2026 TIOBE Index](https://www.tiobe.com/tiobe-index/).

## Build and test

Use the .NET SDK, .NET Framework 4.8 targeting pack, Windows SDK 10.0.19041.0 and PowerShell. The first restore requires NuGet access. From the repository root, run these commands.

```powershell
.\Build.ps1
powershell.exe -NoProfile -File .\tests\Test-Core.ps1 -Scheduler
dotnet run --project .\tests\RitmoTests.csproj -c Release
```

The portable build is in `dist\Ritmo`. Tests use disposable Git repositories. The optional scheduler test registers and removes a temporary task. The window test needs a graphical session. Run tests outside your daily schedule.

The interface lives in `ui/`. Language templates are in `ui/catalog.json`. The `core/` directory contains scheduling, daily allocation, example generation, Git operations and notifications. Earlier sample programs remain in their language folders.

## Credits

[LibGit2Sharp](https://github.com/libgit2/libgit2sharp), [libgit2](https://github.com/libgit2/libgit2/tree/5853918c4c6a7b12f8becf4bd11ff4362ebb9020), [WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4370.26), [Inter](https://github.com/rsms/inter) and [Devicon](https://github.com/devicons/devicon). Third-party notices are in [licenses](licenses/). Language marks belong to their respective owners.
