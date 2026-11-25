// Портативная кнопка выключения компьютера для Windows 10/11.
// Один exe, без установки, без реестра, без зависимостей кроме .NET Framework 4.x
// (входит в состав Windows 10).
//
// Окна подтверждения нет: запуск сразу ставит штатное завершение работы
// с задержкой (по умолчанию 10 секунд). В течение задержки выключение можно
// отменить тем же exe с аргументом /a. Принудительное закрытие программ (/f)
// не используется никогда: Windows закрывает программы штатным образом.
//
// Программа только выключает. Обновления Windows она не проверяет и в их
// установку не вмешивается: этим занимается сама Windows и отдельная
// программа восстановления загрузчика (папка BootRescue).
//
// Сборка: csc.exe /target:winexe /codepage:65001 /win32icon:icon.ico /win32manifest:app.manifest

using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("Выключение компьютера")]
[assembly: AssemblyDescription("Портативная кнопка выключения компьютера")]
[assembly: AssemblyProduct("ShutdownPC")]
[assembly: AssemblyCopyright("")]
[assembly: AssemblyVersion("1.4.0.0")]
[assembly: AssemblyFileVersion("1.4.0.0")]

internal static class Program
{
    private const int DefaultDelay = 10;

    private static bool s_restart;
    private static bool s_cancel;
    private static bool s_dryRun;
    private static bool s_help;
    private static int s_delay = DefaultDelay;

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        ParseArgs(args);

        if (s_help)
        {
            ShowHelp();
            return 0;
        }

        string commandArgs = BuildCommandLine();

        if (s_dryRun)
        {
            WriteDryRunLog(commandArgs);
            return 0;
        }

        try
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
            psi.Arguments = commandArgs;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WindowStyle = ProcessWindowStyle.Hidden;

            Process proc = Process.Start(psi);

            if (s_cancel)
            {
                if (proc == null) return 0;
                if (!proc.WaitForExit(5000)) return 0;
                if (proc.ExitCode == 0) return 0;

                MessageBox.Show(
                    "Выключение не запланировано — отменять нечего.",
                    "Выключение компьютера",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return 4;
            }

            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                (s_cancel ? "Не удалось отменить выключение." : "Не удалось выполнить выключение.") +
                Environment.NewLine + Environment.NewLine + ex.Message,
                "Выключение компьютера",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 3;
        }
    }

    // ---------------------------------------------------------------- аргументы

    private static void ParseArgs(string[] args)
    {
        if (args == null) return;

        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == null) continue;
            string a = args[i].Trim().ToLowerInvariant();
            if (a.Length == 0) continue;

            if (a == "/?" || a == "-?" || a == "/h" || a == "-h" || a == "/help" || a == "--help")
            {
                s_help = true;
            }
            else if (a == "/a" || "-a" == a || a == "/cancel" || a == "--cancel" || a == "/abort" || a == "--abort")
            {
                s_cancel = true;
            }
            else if (a == "/r" || "-r" == a || a == "/restart" || a == "--restart")
            {
                s_restart = true;
            }
            else if (a == "/dry" || a == "/dry-run" || a == "--dry-run")
            {
                s_dryRun = true;
            }
            else if (a == "/t" || "-t" == a || a == "/delay" || a == "--delay")
            {
                if (i + 1 < args.Length)
                {
                    int value;
                    if (int.TryParse(args[i + 1], out value))
                    {
                        s_delay = ClampDelay(value);
                        i++;
                    }
                }
            }
            else if (a.StartsWith("/t:") || a.StartsWith("-t:") || a.StartsWith("/delay=") || a.StartsWith("--delay="))
            {
                int sep = a.IndexOf(':');
                if (sep < 0) sep = a.IndexOf('=');
                if (sep >= 0)
                {
                    int value;
                    if (int.TryParse(a.Substring(sep + 1), out value)) s_delay = ClampDelay(value);
                }
            }
            // Остальные аргументы (в том числе устаревший /y) игнорируются:
            // окна подтверждения больше нет, ярлыки со старыми ключами работают.
        }
    }

    private static int ClampDelay(int value)
    {
        if (value < 0) return 0;
        if (value > 600) return 600;
        return value;
    }

    private static string BuildCommandLine()
    {
        if (s_cancel) return "/a";

        StringBuilder sb = new StringBuilder();
        sb.Append(s_restart ? "/r" : "/s");
        sb.Append(" /t ");
        sb.Append(s_delay.ToString());
        return sb.ToString();
    }

    // ---------------------------------------------------------------- служебное

    private static void WriteDryRunLog(string commandArgs)
    {
        string text =
            "Команда: shutdown.exe " + commandArgs + Environment.NewLine +
            "Действие: " + (s_cancel ? "отмена" : (s_restart ? "перезагрузка" : "выключение")) + Environment.NewLine +
            "Задержка: " + (s_cancel ? 0 : s_delay).ToString() + " с" + Environment.NewLine;

        // Журнал пишется рядом с программой. Если папка недоступна для записи
        // (например, программа лежит на диске только для чтения), используется
        // временная папка. Повторы нужны потому, что антивирус может ненадолго
        // задерживать только что созданный файл.
        string[] folders = new string[]
        {
            Path.GetDirectoryName(Application.ExecutablePath),
            Path.GetTempPath()
        };

        for (int i = 0; i < folders.Length; i++)
        {
            string folder = folders[i];
            if (string.IsNullOrEmpty(folder)) continue;

            string file = Path.Combine(folder, "dry-run.log");
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    File.WriteAllText(file, text, new UTF8Encoding(true));
                    return;
                }
                catch
                {
                    System.Threading.Thread.Sleep(120);
                }
            }
        }
    }

    private static void ShowHelp()
    {
        string text =
            "Портативная кнопка выключения компьютера." + Environment.NewLine +
            Environment.NewLine +
            "Запуск без аргументов закрывает программы штатным образом и выключает" + Environment.NewLine +
            "компьютер с задержкой 10 секунд. В течение задержки выключение можно" + Environment.NewLine +
            "отменить этим же файлом с аргументом /a." + Environment.NewLine +
            Environment.NewLine +
            "Аргументы:" + Environment.NewLine +
            "  /a            отменить запланированное выключение" + Environment.NewLine +
            "  /r            перезагрузка вместо выключения" + Environment.NewLine +
            "  /t:30         задержка в секундах, 0-600, по умолчанию 10" + Environment.NewLine +
            "  /t:0          без задержки, отменить будет нельзя" + Environment.NewLine +
            "  /dry-run      показать команду, ничего не выключая" + Environment.NewLine +
            "  /?            эта справка" + Environment.NewLine +
            Environment.NewLine +
            "Программы не закрываются принудительно: Windows закрывает их сама," + Environment.NewLine +
            "штатным образом, с сохранением данных.";

        MessageBox.Show(text, "Выключение компьютера", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
