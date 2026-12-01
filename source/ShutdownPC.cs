// Портативная кнопка выключения компьютера для Windows 10/11.
// Один exe, без установки, без реестра, без зависимостей кроме .NET Framework 4.x
// (входит в состав Windows 10).
//
// Окна подтверждения нет: запуск сразу ставит штатное завершение работы
// с задержкой (по умолчанию 10 секунд). На время задержки показывается
// небольшое окно с обратным отсчётом и кнопкой "Отмена": она прерывает
// выключение. То же самое делает закрытие окна. Принудительное закрытие
// программ (/f) не используется никогда: Windows закрывает программы
// штатным образом.
//
// Программа только выключает. Обновления Windows она не проверяет и в их
// установку не вмешивается: этим занимается сама Windows и отдельная
// программа восстановления загрузчика (папка BootRescue).
//
// Сборка: csc.exe /target:winexe /codepage:65001 /win32icon:icon.ico /win32manifest:app.manifest

using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("Выключение компьютера")]
[assembly: AssemblyDescription("Портативная кнопка выключения компьютера")]
[assembly: AssemblyProduct("ShutdownPC")]
[assembly: AssemblyCopyright("")]
[assembly: AssemblyVersion("1.5.0.0")]
[assembly: AssemblyFileVersion("1.5.0.0")]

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
            if (s_cancel)
            {
                int cancelCode = Execute("/a");
                if (cancelCode == -1) return 0;
                if (cancelCode == 0) return 0;

                MessageBox.Show(
                    "Выключение не запланировано — отменять нечего.",
                    "Выключение компьютера",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return 4;
            }

            // Отсчёт ведёт сама программа, а не Windows: иначе система
            // показывает своё синее окно и перекрывает наше.
            if (s_delay > 0)
            {
                bool created;
                using (System.Threading.Mutex guard = new System.Threading.Mutex(true, "ShutdownPC.Countdown", out created))
                {
                    // Второй запуск во время отсчёта ничего не делает.
                    if (!created) return 6;

                    try
                    {
                        using (CountdownForm form = new CountdownForm(s_delay, s_restart))
                        {
                            Application.Run(form);
                        }
                    }
                    finally
                    {
                        guard.ReleaseMutex();
                    }
                }
                return 0;
            }

            Execute(s_restart ? "/r /t 0" : "/s /t 0");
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

    // Запускает системный shutdown.exe и возвращает его код возврата.
    // -1 означает, что запустить не удалось.
    internal static int Execute(string arguments)
    {
        ProcessStartInfo psi = new ProcessStartInfo();
        psi.FileName = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
        psi.Arguments = arguments;
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.WindowStyle = ProcessWindowStyle.Hidden;

        Process proc = Process.Start(psi);
        if (proc == null) return -1;
        if (!proc.WaitForExit(15000)) return -1;
        return proc.ExitCode;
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
        sb.Append(" /t 0");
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
            "Запуск без аргументов показывает окно с обратным отсчётом на 10 секунд," + Environment.NewLine +
            "после чего закрывает программы штатным образом и выключает компьютер." + Environment.NewLine +
            "Кнопка «Отмена» в окне прерывает отсчёт: пока он идёт, выключение" + Environment.NewLine +
            "ещё не запланировано." + Environment.NewLine +
            Environment.NewLine +
            "Аргументы:" + Environment.NewLine +
            "  /a            отменить выключение, назначенное другим способом" + Environment.NewLine +
            "  /r            перезагрузка вместо выключения" + Environment.NewLine +
            "  /t:30         задержка в секундах, 0-600, по умолчанию 10" + Environment.NewLine +
            "  /t:0          без отсчёта, сразу" + Environment.NewLine +
            "  /dry-run      показать команду, ничего не выключая" + Environment.NewLine +
            "  /?            эта справка" + Environment.NewLine +
            Environment.NewLine +
            "Программы не закрываются принудительно: Windows закрывает их сама," + Environment.NewLine +
            "штатным образом, с сохранением данных.";

        MessageBox.Show(text, "Выключение компьютера", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}

// Окно обратного отсчёта. Отсчёт ведёт сама программа: пока он идёт,
// выключение ещё не запланировано, поэтому «Отмена» — это просто закрытие
// окна. Когда счёт дошёл до нуля, вызывается shutdown.exe с нулевой
// задержкой, и появляется уже только системное закрытие программ.
internal sealed class CountdownForm : Form
{
    private const int ButtonHeight = 44;

    private int remaining;
    private readonly bool restart;
    private readonly Timer timer;
    private readonly Label label;

    internal CountdownForm(int seconds, bool restart)
    {
        remaining = seconds;
        this.restart = restart;

        Text = "Выключение компьютера";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowIcon = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        ClientSize = new Size(330, 150);
        BackColor = SystemColors.Window;
        Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);

        label = new Label();
        // AutoSize не даёт тексту переноситься на вторую строку: подпись
        // всегда в одну строку, окно при необходимости расширяется.
        label.AutoSize = true;
        label.TextAlign = ContentAlignment.MiddleCenter;
        label.Font = new Font("Segoe UI", 22F, FontStyle.Regular, GraphicsUnit.Point);

        Button cancel = new Button();
        cancel.Text = "Отмена";
        cancel.Dock = DockStyle.Bottom;
        cancel.Height = ButtonHeight;
        cancel.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold, GraphicsUnit.Point);
        // Спокойный серый в тон рамке окна: кнопка читается как главное
        // действие, но не спорит с системным оформлением.
        cancel.FlatStyle = FlatStyle.Flat;
        cancel.FlatAppearance.BorderSize = 1;
        cancel.FlatAppearance.BorderColor = Color.FromArgb(173, 173, 173);
        cancel.BackColor = Color.FromArgb(228, 228, 228);
        cancel.ForeColor = Color.FromArgb(32, 32, 32);
        cancel.FlatAppearance.MouseOverBackColor = Color.FromArgb(214, 214, 214);
        cancel.FlatAppearance.MouseDownBackColor = Color.FromArgb(200, 200, 200);
        cancel.Click += new EventHandler(OnCancelButton);
        CancelButton = cancel;

        Controls.Add(label);
        Controls.Add(cancel);

        UpdateLabel();

        timer = new Timer();
        timer.Interval = 1000;
        timer.Tick += new EventHandler(OnTick);
        timer.Start();
    }

    private void UpdateLabel()
    {
        label.Text = "Выключение через " + remaining.ToString() + " с";

        // Ширина окна подгоняется под строку, чтобы она гарантированно
        // помещалась целиком и не переносилась.
        int needed = label.Width + 56;
        if (ClientSize.Width < needed)
        {
            ClientSize = new Size(needed, ClientSize.Height);
        }

        label.Left = (ClientSize.Width - label.Width) / 2;
        label.Top = (ClientSize.Height - ButtonHeight - label.Height) / 2;
    }

    private void OnTick(object sender, EventArgs e)
    {
        remaining--;
        if (remaining <= 0)
        {
            timer.Stop();
            StartShutdown();
            Close();
            return;
        }
        UpdateLabel();
    }

    private void OnCancelButton(object sender, EventArgs e)
    {
        // Пока идёт отсчёт, выключение ещё не запланировано: достаточно
        // закрыть окно. Отменять в Windows нечего.
        timer.Stop();
        Close();
    }

    private void StartShutdown()
    {
        string arguments = restart ? "/r /t 0" : "/s /t 0";

        try
        {
            int code = Program.Execute(arguments);
            if (code != 0)
            {
                MessageBox.Show(
                    (code == -1
                        ? "Не удалось запустить shutdown.exe."
                        : "Windows отказалась выполнить выключение, код " + code.ToString() + ".") +
                    Environment.NewLine + Environment.NewLine +
                    "Попробуйте выключить компьютер через меню «Пуск».",
                    "Выключение компьютера",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Не удалось выполнить выключение." + Environment.NewLine + Environment.NewLine + ex.Message,
                "Выключение компьютера",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
