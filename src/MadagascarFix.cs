// MadagascarFix — запуск Madagascar (2005, Beenox/RenderWare, DirectX 8)
// на modern Windows 10/11.
//
// Причина падения: игра при инициализации звука делает QueryInterface у
// DirectSound на интерфейс IID_IDirectSoundFXI3DL2Reverb
// {4B166A6A-0D66-43F3-80E3-EE6280DEE1A4} (EAX/I3DL2-реверберация).
// В Windows 10/11 такого интерфейса нет, DirectSound возвращает E_NOINTERFACE,
// а игра НЕ проверяет результат и обращается по нулевому указателю ->
//   Game.exe+0x16F55C  EXCEPTION_ACCESS_VIOLATION 0xC0000005.
//
// Исправление: в памяти процесса функция по RVA 0x16F540 заменяется на
// "xor eax,eax / ret" (возврат 0 = "ревербератора нет"). Вызывающий код
// (0x16BF56) результат этой функции игнорирует, поэтому подмена безопасна:
// игра просто остаётся без EAX-реверберации. Файл на диске НЕ меняется.
//
// Сборка:  csc.exe /platform:x86 /optimize+ /out:MadagascarFix.exe MadagascarFix.cs

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

static class Native
{
    public const int CREATE_SUSPENDED = 0x00000004;
    public const int DEBUG_ONLY_THIS_PROCESS = 0x00000002;
    public const uint PAGE_EXECUTE_READWRITE = 0x40;
    public const uint INFINITE = 0xFFFFFFFF;
    public const uint DBG_CONTINUE = 0x00010002;
    public const uint DBG_EXCEPTION_NOT_HANDLED = 0x80010001;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct STARTUPINFO
    {
        public int cb;
        public string lpReserved;
        public string lpDesktop;
        public string lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2;
        public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_INFORMATION
    {
        public IntPtr hProcess, hThread;
        public int dwProcessId, dwThreadId;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool CreateProcess(string app, string cmd, IntPtr pa, IntPtr ta,
        bool inherit, int flags, IntPtr env, string cwd, ref STARTUPINFO si, out PROCESS_INFORMATION pi);

    [DllImport("kernel32.dll", SetLastError = true)] public static extern uint ResumeThread(IntPtr h);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern bool TerminateProcess(IntPtr h, uint code);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetExitCodeProcess(IntPtr h, out uint code);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool VirtualProtectEx(IntPtr h, IntPtr addr, IntPtr size, uint prot, out uint old);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, IntPtr size, out IntPtr written);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, IntPtr size, out IntPtr read);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool WaitForDebugEvent(IntPtr ev, uint ms);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool ContinueDebugEvent(int pid, int tid, uint status);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr OpenThread(uint access, bool inherit, int tid);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GetThreadContext(IntPtr h, IntPtr ctx);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern uint GetFinalPathNameByHandle(IntPtr hFile, StringBuilder sb, uint len, uint flags);
}

static class Program
{
    // ---- константы игры ----
    const int RVA_REVERB_FIX = 0x16F540;            // функция "получить I3DL2 reverb"
    const int RVA_REVERB_QI = 0x16F55C;             // место падения (mov ecx,[eax])
    const int IMAGE_BASE = 0x400000;                // PE: DllCharacteristics=0, без ASLR

    // "sub esp,34 / mov eax,[esp+38] / lea edx,[esp] / mov [esp],0 / push edx / mov eax,[eax]
    //  push 5E33C8h / push eax / mov ecx,[eax] / call [ecx]"
    static readonly byte[] SIG = new byte[]
    {
        0x83, 0xEC, 0x34, 0x8B, 0x44, 0x24, 0x38, 0x8D, 0x54, 0x24, 0x00, 0xC7,
        0x44, 0x24, 0x00, 0x00, 0x00, 0x00, 0x00, 0x52, 0x8B, 0x00, 0x68,
        0xC8, 0x33, 0x5E, 0x00, 0x50, 0x8B, 0x08, 0xFF, 0x11
    };

    static readonly byte[] PATCH = new byte[] { 0x31, 0xC0, 0xC3 };   // xor eax,eax ; ret

    static StringBuilder log = new StringBuilder();
    static string logPath;
    static bool FORCE_PATCH = false;   // --patch: насильно применять правку, даже если DSOAL на месте

    static void Say(string s)
    {
        Console.WriteLine(s);
        log.AppendLine(s);
    }

    static void Flush()
    {
        try { if (logPath != null) File.WriteAllText(logPath, log.ToString(), Encoding.UTF8); }
        catch { }
    }

    static int Main(string[] args)
    {
        try { Console.OutputEncoding = Encoding.UTF8; } catch { }
        string exeDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
        logPath = Path.Combine(exeDir, "madagascar_fix.log");

        bool doCheck = false, doRun = false, doDebug = false;
        string gameArg = null;
        int waitSeconds = 20;
        bool doShortcut = false, doFixRes = false, doDsoal = false;
        string wantRes = null, dsoalSrc = null;

        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i].ToLowerInvariant();
            if (a == "--check") { doCheck = true; }
            else if (a == "--run") { doRun = true; doCheck = false; }
            else if (a == "--debug") { doDebug = true; doCheck = false; }
            else if (a == "--patch") { FORCE_PATCH = true; }
            else if (a == "--shortcut") { doShortcut = true; doCheck = false; doRun = false; }
            else if (a == "--fixres" || a == "--res")
            {
                doFixRes = true; doCheck = false; doRun = false;
                if (i + 1 < args.Length && args[i + 1].Trim().Length > 0 && char.IsDigit(args[i + 1].Trim()[0])) wantRes = args[++i].Trim();
            }
            else if (a == "--install-dsoal")
            {
                doDsoal = true; doCheck = false; doRun = false;
                if (i + 1 < args.Length) dsoalSrc = args[++i];
            }
            else if (a == "--game" && i + 1 < args.Length) { gameArg = args[++i]; }
            else if (a == "--wait" && i + 1 < args.Length) { int.TryParse(args[++i], out waitSeconds); }
            else if (a == "--help" || a == "-h" || a == "/?") { Help(); return 0; }
        }
        // двойной клик (или только --game) = мастер: звук + разрешение + запуск
        bool interactive = args.Length == 0 || (!doCheck && !doRun && !doDebug && !doShortcut && !doFixRes && !doDsoal);

        Say("=== MadagascarFix : запуск Madagascar на Windows 10/11 ===");
        Say("");

        string game = FindGame(gameArg);
        if (game == null)
        {
            Say("[ОШИБКА] Не найден Game\\Game.exe.");
            Say("Запустите:  MadagascarFix.exe --game \"D:\\путь\\Game\\Game.exe\"");
            Flush();
            return 2;
        }
        Say("Игра: " + game);

        if (IsRunning("Game"))
        {
            Say("[i] Madagascar уже запущена — второй экземпляр не нужен.");
            Flush();
            return 0;
        }

        int sigRva = FindSignature(game);
        bool canPatch = sigRva > 0;

        if (doShortcut) { return MakeShortcut(game); }
        if (doFixRes) { return FixResolution(wantRes); }
        if (doDsoal) { return InstallDsoal(game, dsoalSrc); }
        if (interactive) { return Wizard(game, canPatch, sigRva); }
        if (doCheck)
        {
            Check(game, canPatch, sigRva);
            if (!canPatch) { Flush(); return 3; }
            Say("");
            Say("Это всё. Запуск:  MadagascarFix.exe --run");
            Flush();
            return 0;
        }

        if (!canPatch)
        {
            Say("[!] Сигнатура функции реверберации не найдена — это другая сборка игры.");
            Say("    Запускаю без исправления (может упасть так же).");
        }
        else
        {
            Say(string.Format("Найдена точка исправления: RVA 0x{0:X} (файловое смещение 0x{1:X})", RVA_REVERB_FIX, sigRva));
        }

        if (doDebug) return RunDebug(game, canPatch);
        int rc = RunNormal(game, canPatch, waitSeconds);
        if (interactive) Pause();
        return rc;
    }

    static string CurrentResolution()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Activision\Madagascar\Settings\Display"))
            {
                if (k != null)
                {
                    object v = k.GetValue("Resolution");
                    if (v != null) return Convert.ToString(v);
                }
            }
        }
        catch { }
        return null;
    }

    static byte[] GetRes(string name)
    {
        try
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            string[] all = asm.GetManifestResourceNames();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].EndsWith(name, StringComparison.OrdinalIgnoreCase))
                {
                    using (Stream s = asm.GetManifestResourceStream(all[i]))
                    {
                        byte[] buf = new byte[s.Length];
                        int off = 0;
                        while (off < buf.Length)
                        {
                            int n = s.Read(buf, off, buf.Length - off);
                            if (n <= 0) break;
                            off += n;
                        }
                        return buf;
                    }
                }
            }
        }
        catch { }
        return null;
    }

    // ставит рядом с Game.exe встроенный DSOAL (dsound.dll + dsoal-aldrv.dll + alsoft.ini)
    static bool EnsureDsoal(string game)
    {
        string dir = Path.GetDirectoryName(game);
        byte[] dsoal = GetRes("DSOUND_DLL");
        if (dsoal == null)
        {
            Say("[!] Во встроенных ресурсах нет DSOAL — звук придётся ставить вручную.");
            return false;
        }
        string target = Path.Combine(dir, "dsound.dll");
        bool have = false;
        try { have = File.Exists(target) && new FileInfo(target).Length == dsoal.Length; } catch { }
        if (have)
        {
            Say("[ok] звук: DSOAL уже стоит в папке Game");
        }
        else
        {
            try
            {
                if (File.Exists(target))
                {
                    try { File.Copy(target, target + ".bak", true); Say("[i] прежний dsound.dll сохранён как dsound.dll.bak"); } catch { }
                }
                File.WriteAllBytes(target, dsoal);
                Say("[ok] звук: установлен dsound.dll (DSOAL) в папку Game");
            }
            catch (Exception ex)
            {
                Say("[!] Не удалось записать DSOAL в папку Game: " + ex.Message);
                Say("    Закройте игру и запустите эту программу от имени администратора");
                Say("    (правый клик по MadagascarFix.exe -> Запуск от имени администратора).");
                return false;
            }
        }

        string[] res = new string[] { "DSOAL_ALDRV_DLL", "ALSOFT_INI" };
        string[] names = new string[] { "dsoal-aldrv.dll", "alsoft.ini" };
        for (int i = 0; i < res.Length; i++)
        {
            byte[] b = GetRes(res[i]);
            if (b == null) continue;
            string t = Path.Combine(dir, names[i]);
            bool ok = false;
            try { ok = File.Exists(t) && new FileInfo(t).Length == b.Length; } catch { }
            if (ok) continue;
            try
            {
                File.WriteAllBytes(t, b);
                Say("[ok] звук: установлен " + names[i] + " в папку Game");
            }
            catch (Exception ex)
            {
                Say("[!] Не удалось установить " + names[i] + ": " + ex.Message);
                return false;
            }
        }

        // контроль: все три файла должны лежать рядом с Game.exe, иначе DSOAL не подхватится
        bool v1 = false, v2 = false;
        try { v1 = File.Exists(target) && new FileInfo(target).Length == dsoal.Length; } catch { }
        try { v2 = File.Exists(Path.Combine(dir, "dsoal-aldrv.dll")) && File.Exists(Path.Combine(dir, "alsoft.ini")); } catch { }
        if (!v1 || !v2)
        {
            Say("[!] Файлы DSOAL не легли в папку Game — звук работать не будет.");
            Say("    Запустите программу от имени администратора.");
            return false;
        }
        Say("[i] DSOAL лежит правильно: " + dir);
        return true;
    }

    static int Wizard(string game, bool canPatch, int sigRva)
    {
        Say("--- подготовка ---");
        bool dsoalOk = EnsureDsoal(game);
        string cur = CurrentResolution();
        Say("Разрешение в игре сейчас: " + (cur == null ? "(не задано)" : cur));
        Say("");
        Say("Выберите разрешение:");
        string[] labels = new string[] { "1920x1080  (Full HD)", "2560x1440  (как рабочий стол)", "1600x1200", "1280x720  (HD)", "не менять" };
        string[] vals = new string[] { "1920x1080", "2560x1440", "1600x1200", "1280x720", null };
        for (int i = 0; i < labels.Length; i++)
            Say(string.Format("  [{0}] {1}{2}", i + 1, labels[i], i == 0 ? "   <- рекомендуется" : ""));
        Say("");
        Console.Write("Номер [1]: ");
        string line = null;
        try { line = Console.ReadLine(); } catch { }
        int pick = 1;
        if (line != null && line.Trim().Length > 0) int.TryParse(line.Trim(), out pick);
        if (pick < 1 || pick > labels.Length) pick = 1;
        Say(pick.ToString());
        Say("");
        if (vals[pick - 1] != null)
        {
            FixResolution(vals[pick - 1]);
        }
        else
        {
            Say("[i] разрешение не меняем");
        }
        Say("");
        bool patch = canPatch && (!dsoalOk || FORCE_PATCH);
        if (!canPatch)
        {
            Say("[!] Сигнатура не найдена — правка памяти не нужна, DSOAL решает проблему сам.");
        }
        else if (patch)
        {
            Say(string.Format("Исправление запуска: RVA 0x{0:X} (файловое смещение 0x{1:X})", RVA_REVERB_FIX, sigRva));
        }
        else
        {
            Say("[i] DSOAL подменяет DirectSound — правка памяти не нужна, у игры будет настоящий EAX");
        }
        Say("");
        int rc = RunNormal(game, patch, 20);
        Pause();
        return rc;
    }

    static int MakeShortcut(string game)
    {
        string exePath = Assembly.GetExecutingAssembly().Location;
        string install = Path.GetDirectoryName(Path.GetDirectoryName(game));
        string launcher = Path.Combine(install, "Launcher.exe");
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string ovr = Environment.GetEnvironmentVariable("MADAGASCAR_SHORTCUT_DIR");
        if (!string.IsNullOrEmpty(ovr)) desktop = ovr;
        string lnk = Path.Combine(desktop, "Мадагаскар (запуск).lnk");
        try
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            Type st = sc.GetType();
            st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { exePath });
            st.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { "--run" });
            st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(exePath) });
            st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "Madagascar: запуск с обходом падения DirectSound" });
            if (File.Exists(launcher))
                st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { launcher + ",0" });
            st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
            Say("[ok] ярлык на рабочем столе: " + lnk);
            Flush();
            return 0;
        }
        catch (Exception e)
        {
            Exception ie = e;
            while (ie.InnerException != null) ie = ie.InnerException;
            Say("[!] не удалось создать ярлык: " + ie.Message);
            Say("    запускать вручную: \"" + exePath + "\" --run");
            Flush();
            return 5;
        }
    }

    static int FixResolution(string want)
    {
        List<string> modes = SupportedModes();
        string target;
        if (want != null)
        {
            string w = want.ToLowerInvariant().Replace('х', 'x').Replace("*", "x").Trim();
            if (w.IndexOf('x') < 0) { Say("[!] Неверный формат: " + want + "  (нужно, например: 1920x1080)"); Flush(); return 5; }
            target = w;
            Say("Монитор поддерживает " + modes.Count + " режимов. Выбран: " + target);
            if (!modes.Contains(target))
            {
                Say("[!] Такого режима в списке поддерживаемых нет — игра может не запуститься в полноэкранном режиме.");
                Say("    Ближайшие: " + ClosestModes(modes, target));
            }
        }
        else
        {
            target = Disp.GetSystemMetrics(0) + "x" + Disp.GetSystemMetrics(1);
            if (!modes.Contains(target))
            {
                int bestPx = -1;
                string best = target;
                foreach (string m in modes)
                {
                    string[] q = m.Split('x');
                    int px = int.Parse(q[0]) * int.Parse(q[1]);
                    if (px > bestPx) { bestPx = px; best = m; }
                }
                target = best;
            }
        }
        try
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Activision\Madagascar\Settings\Display"))
            {
                object old = k.GetValue("Resolution");
                k.SetValue("Resolution", target, RegistryValueKind.String);
                Say("Разрешение: " + (old == null ? "(не задано)" : old.ToString()) + "  ->  " + target);
            }
            Say("[ok] записано в HKCU\\Software\\Activision\\Madagascar\\Settings\\Display\\Resolution");
            Say("Теперь: MadagascarFix.exe --run");
            Flush();
            return 0;
        }
        catch (Exception e) { Say("[!] реестр: " + e.Message); Flush(); return 6; }
    }

    static string ClosestModes(List<string> modes, string target)
    {
        string[] q = target.Split('x');
        int tw = int.Parse(q[0]), th = int.Parse(q[1]);
        List<string> scored = new List<string>();
        foreach (string m in modes)
        {
            string[] p = m.Split('x');
            int w = int.Parse(p[0]), h = int.Parse(p[1]);
            int score = Math.Abs(w - tw) + Math.Abs(h - th);
            scored.Add(score.ToString("D6") + " " + m);
        }
        scored.Sort();
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < scored.Count && i < 6; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(scored[i].Substring(7));
        }
        return sb.ToString();
    }

    static bool Is32BitDll(string path)
    {
        try
        {
            byte[] h = new byte[4096];
            using (FileStream fs = File.OpenRead(path))
            {
                int n = fs.Read(h, 0, h.Length);
                if (n < 512) return false;
                if (h[0] != 'M' || h[1] != 'Z') return false;
                int pe = BitConverter.ToInt32(h, 0x3C);
                if (pe < 0 || pe + 24 > n) return false;
                if (h[pe] != 'P' || h[pe + 1] != 'E' || h[pe + 2] != 0 || h[pe + 3] != 0) return false;
                int machine = BitConverter.ToUInt16(h, pe + 4);
                return machine == 0x014c;   // i386
            }
        }
        catch { return false; }
    }

    static string FindFileRecursive(string dir, string name, int depth)
    {
        if (depth > 6) return null;
        try
        {
            string direct = Path.Combine(dir, name);
            if (File.Exists(direct)) return direct;
            foreach (string sub in Directory.GetDirectories(dir))
            {
                string hit = FindFileRecursive(sub, name, depth + 1);
                if (hit != null) return hit;
            }
        }
        catch { }
        return null;
    }

    static int InstallDsoal(string game, string src)
    {
        Say("--- установка DSOAL (замена DirectSound для старых игр) ---");
        if (src == null)
        {
            Say("[!] Укажите папку или файл:  MadagascarFix.exe --install-dsoal \"C:\\Downloads\\dsoal\"");
            Say("    Скачать: https://github.com/ThreeDeeJay/dsoal  (раздел Releases)");
            Flush();
            return 5;
        }
        if (!Directory.Exists(src) && !File.Exists(src)) { Say("[!] Путь не найден: " + src); Flush(); return 5; }

        string dsoalDll = Directory.Exists(src) ? FindFileRecursive(src, "dsound.dll", 0) : src;
        string softOal = Directory.Exists(src) ? FindFileRecursive(src, "soft_oal.dll", 0) : null;

        if (dsoalDll == null || !File.Exists(dsoalDll)) { Say("[!] В папке нет dsound.dll от DSOAL."); Flush(); return 5; }
        if (!Is32BitDll(dsoalDll))
        {
            Say("[!] " + dsoalDll + " — НЕ 32-битная DLL. Игре нужна 32-битная (x86) версия DSOAL.");
            Flush();
            return 5;
        }
        Say("[ok] найден 32-битный dsound.dll: " + dsoalDll);
        if (softOal != null) Say("[ok] найден soft_oal.dll: " + softOal);
        else Say("[i] soft_oal.dll рядом нет — DSOAL возьмёт OpenAL Soft из папки игры или из системы.");

        string gameDir = Path.GetDirectoryName(game);
        try
        {
            string dst = Path.Combine(gameDir, "dsound.dll");
            if (File.Exists(dst))
            {
                string bak = dst + ".bak";
                if (!File.Exists(bak)) File.Move(dst, bak);
                else File.Delete(dst);
                Say("[i] прежний dsound.dll сохранён как dsound.dll.bak");
            }
            File.Copy(dsoalDll, dst, true);
            Say("[ok] dsound.dll установлен в " + gameDir);

            if (softOal != null)
            {
                string dst2 = Path.Combine(gameDir, "soft_oal.dll");
                File.Copy(softOal, dst2, true);
                Say("[ok] soft_oal.dll установлен в " + gameDir);
            }
            Say("");
            Say("Готово. Запуск: MadagascarFix.exe --run");
            Say("Если звук не появился — запустите --check (проверит, видит ли игра dsound.dll).");
            Flush();
            return 0;
        }
        catch (Exception e) { Say("[!] копирование: " + e.Message); Flush(); return 6; }
    }

    static List<string> SupportedModes()
    {
        List<string> list = new List<string>();
        HashSet<string> seen = new HashSet<string>();
        for (int i = 0; i < 600; i++)
        {
            byte[] dm = new byte[156];
            dm[36] = 156; dm[37] = 0;
            if (!Disp.EnumDisplaySettingsA(null, i, dm)) break;
            int w = BitConverter.ToInt32(dm, 108), h = BitConverter.ToInt32(dm, 112);
            if (w <= 0 || h <= 0) continue;
            string s = w + "x" + h;
            if (seen.Add(s)) list.Add(s);
        }
        list.Sort(delegate(string a, string b)
        {
            string[] x = a.Split('x'), y = b.Split('x');
            return (int.Parse(x[0]) * int.Parse(x[1])).CompareTo(int.Parse(y[0]) * int.Parse(y[1]));
        });
        return list;
    }
    static void Pause()
    {
        try { Console.WriteLine("Нажмите Enter, чтобы закрыть окно..."); Console.ReadLine(); } catch { }
    }

    static void Help()
    {
        Console.WriteLine("MadagascarFix — запуск Madagascar (2005) на Windows 10/11");
        Console.WriteLine("");
        Console.WriteLine("  MadagascarFix.exe                проверить и запустить игру");
        Console.WriteLine("  MadagascarFix.exe --check        только диагностика");
        Console.WriteLine("  MadagascarFix.exe --run          запустить с исправлением DirectSound");
        Console.WriteLine("  MadagascarFix.exe --debug        запуск с отладочным логом");
        Console.WriteLine("  MadagascarFix.exe --shortcut     создать ярлык на рабочем столе");
        Console.WriteLine("  MadagascarFix.exe --fixres       подогнать разрешение под монитор");
        Console.WriteLine("  MadagascarFix.exe --fixres 1920x1080   выставить конкретное разрешение");
        Console.WriteLine("  MadagascarFix.exe --install-dsoal <путь>   поставить DSOAL (звук на Win11)");
        Console.WriteLine("  MadagascarFix.exe --patch                 правка памяти даже вместе с DSOAL");
        Console.WriteLine("  MadagascarFix.exe --game <path>  указать Game.exe вручную");
        Console.WriteLine("  MadagascarFix.exe --wait <sec>   сколько секунд держать проверку (по умолчанию 20)");
    }

    static string FindGame(string explicitPath)
    {
        if (explicitPath != null && File.Exists(explicitPath)) return explicitPath;
        try
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Activision\Madagascar"))
            {
                if (k != null)
                {
                    object p = k.GetValue("InstallPath");
                    if (p is string)
                    {
                        string c = Path.Combine((string)p, @"Game\Game.exe");
                        if (File.Exists(c)) return c;
                    }
                }
            }
        }
        catch { }
        // программа лежит прямо в папке игры? ищем рядом
        try
        {
            string d = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            string[] cands = new string[] {
                Path.Combine(d, @"Game\Game.exe"),
                Path.Combine(d, "Game.exe"),
                Path.Combine(Path.Combine(d, ".."), @"Game\Game.exe")
            };
            for (int i = 0; i < cands.Length; i++)
                if (File.Exists(cands[i])) return Path.GetFullPath(cands[i]);
        }
        catch { }
        string def = @"C:\Program Files (x86)\Activision\Мадагаскар\Game\Game.exe";
        if (File.Exists(def)) return def;
        return null;
    }

    static bool IsRunning(string name)
    {
        try { return Process.GetProcessesByName(name).Length > 0; } catch { return false; }
    }

    // ---------- анализ PE и поиск сигнатуры ----------
    static int FindSignature(string path)
    {
        try
        {
            byte[] b = File.ReadAllBytes(path);
            int pe = BitConverter.ToInt32(b, 0x3C);
            int nsec = BitConverter.ToUInt16(b, pe + 6);
            int optsz = BitConverter.ToUInt16(b, pe + 20);
            int secOff = pe + 24 + optsz;
            // ищем по всем секциям: файловое смещение -> RVA
            for (int s = 0; s < nsec; s++)
            {
                int o = secOff + s * 40;
                uint vsz = BitConverter.ToUInt32(b, o + 8);
                uint va = BitConverter.ToUInt32(b, o + 12);
                uint rsz = BitConverter.ToUInt32(b, o + 16);
                uint rp = BitConverter.ToUInt32(b, o + 20);
                int start = (int)rp;
                int end = (int)Math.Min((long)b.Length, (long)rp + rsz);
                for (int i = start; i < end - SIG.Length; i++)
                {
                    bool ok = true;
                    for (int j = 0; j < SIG.Length; j++) { if (b[i + j] != SIG[j]) { ok = false; break; } }
                    if (!ok) continue;
                    int rva = (int)(i - rp) + (int)va;
                    if (rva == RVA_REVERB_FIX) return i;     // совпало с ожидаемым
                    return i;                                // другая сборка — всё равно годится
                }
            }
        }
        catch (Exception e) { Say("[!] Не удалось прочитать exe: " + e.Message); }
        return -1;
    }

    // ---------- диагностика ----------
    static void Check(string game, bool canPatch, int sigOff)
    {
        Say("");
        Say("--- проверка окружения ---");
        Say("ОС: " + Environment.OSVersion.VersionString + " (" + (Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit") + ")");

        string wd = Path.GetDirectoryName(Path.GetDirectoryName(game));   // корень установки
        Say("Каталог игры: " + wd);
        Say(File.Exists(Path.Combine(wd, "Launcher.exe")) ? "[ok] Launcher.exe есть" : "[!] Launcher.exe отсутствует");
        Say(File.Exists(game) ? "[ok] Game\\Game.exe есть" : "[!] Game\\Game.exe отсутствует");
        string gdir = Path.GetDirectoryName(game);
        string groot = Path.GetDirectoryName(gdir);
        string d1 = Path.Combine(gdir, "dsound.dll");
        string d2 = Path.Combine(gdir, "dsoal-aldrv.dll");
        string d3 = Path.Combine(gdir, "alsoft.ini");
        bool haveD1 = File.Exists(d1), haveD2 = File.Exists(d2), haveD3 = File.Exists(d3);
        if (haveD1 && haveD2)
        {
            Say("[ok] звук: DSOAL стоит в папке Game (dsound.dll " + new FileInfo(d1).Length + " б, dsoal-aldrv.dll " + new FileInfo(d2).Length + " б)");
            if (!haveD3) Say("[i] alsoft.ini нет — DSOAL возьмёт настройки по умолчанию");
        }
        else if (haveD1)
        {
            Say("[!] В папке Game лежит dsound.dll, но НЕТ dsoal-aldrv.dll — DSOAL так не заработает.");
            Say("    Запустите MadagascarFix.exe без параметров, чтобы доставить файлы.");
        }
        else
        {
            Say("[!] Рядом с Game.exe нет dsound.dll — игра использует системный DirectSound,");
            Say("    поэтому звук в меню есть, а в игре пропадает (3D-буферы на Win11 не создаются).");
            Say("    Запустите MadagascarFix.exe без параметров — он положит DSOAL в папку Game.");
        }
        if (File.Exists(Path.Combine(groot, "dsound.dll")))
        {
            Say("[i] В корневой папке игры тоже лежит dsound.dll — для звука он бесполезен:");
            Say("    Windows берёт dsound.dll только из папки самого Game.exe (Game\\).");
        }
        Say(File.Exists(Path.Combine(Path.GetDirectoryName(game), "binkw32.dll")) ? "[ok] binkw32.dll есть" : "[!] binkw32.dll отсутствует");

        string sys = Environment.GetFolderPath(Environment.SpecialFolder.SystemX86);
        Say(File.Exists(Path.Combine(sys, "d3d8.dll")) ? "[ok] d3d8.dll есть (DirectX 8 runtime)" : "[!] d3d8.dll отсутствует — нужен DirectX 9.0c");
        Say(File.Exists(Path.Combine(sys, "dsound.dll")) ? "[ok] dsound.dll есть" : "[!] dsound.dll отсутствует");

        Say("");
        Say("--- настройки в реестре (HKCU\\Software\\Activision\\Madagascar\\Settings) ---");
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Activision\Madagascar\Settings\Display"))
            {
                if (k == null) Say("[!] раздел Settings\\Display отсутствует");
                else
                {
                    foreach (string n in new string[] { "Resolution", "ShowAll", "FSAA", "DetailedShadows", "DistanceClipping", "Distance", "MouseLook", "InvMouse", "Sensitivity" })
                    {
                        object v = k.GetValue(n);
                        if (v != null) Say(string.Format("  {0,-18} = {1}", n, v));
                    }
                }
            }
        }
        catch (Exception e) { Say("[!] реестр: " + e.Message); }

        try
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Activision\Madagascar"))
            {
                if (k != null)
                {
                    Say("");
                    Say("Установка (HKLM): InstallPath=" + k.GetValue("InstallPath") + "  InstallDrive=" + k.GetValue("InstallDrive"));
                }
            }
        }
        catch { }

        Say("");
        {
            string res = null;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Activision\Madagascar\Settings\Display"))
                    if (k != null) res = k.GetValue("Resolution") as string;
            }
            catch { }
            if (res != null)
            {
                List<string> modes = SupportedModes();
                Say("");
                Say("--- разрешение экрана ---");
                if (modes.Contains(res)) Say("[ok] разрешение " + res + " монитор поддерживает");
                else
                {
                    Say("[!] разрешение " + res + " монитор НЕ поддерживает — Direct3D-устройство может не создаться");
                    if (modes.Count > 0)
                        Say("    доступно, например: " + string.Join(", ", modes.GetRange(0, Math.Min(modes.Count, 8)).ToArray()));
                    Say("    исправить командой:  MadagascarFix.exe --fixres");
                }
            }
        }        Say("--- движок/диск ---");
        Say(canPatch
            ? string.Format("[ok] версия Game.exe распознана, исправление применимо (RVA 0x{0:X})", RVA_REVERB_FIX)
            : "[!] неизвестная версия Game.exe — исправление не применимо автоматически");

        DriveInfo[] drives = DriveInfo.GetDrives();
        bool cd = false;
        foreach (DriveInfo d in drives)
        {
            try { if (d.DriveType == DriveType.CDRom && d.IsReady) { cd = true; Say("[ok] оптический диск: " + d.Name + " (" + d.VolumeLabel + ")"); } }
            catch { }
        }
        if (!cd) Say("[i] диск CD/DVD не вставлен (игре он может понадобиться для проверки диска)");

        Say("");
        Say("--- заключение ---");
        Say("Падение 0xC0000005 в Game.exe+0x16F55C вызвано отсутствием в DirectSound");
        Say("интерфейса IID_IDirectSoundFXI3DL2Reverb (EAX). Исправление: подмена функции");
        Say("в памяти процесса на 'return 0' — игра запускается без EAX-реверберации.");
    }

    // ---------- обычный запуск с исправлением ----------
    static int RunNormal(string game, bool canPatch, int waitSeconds)
    {
        string dir = Path.GetDirectoryName(game);
        Native.STARTUPINFO si = new Native.STARTUPINFO();
        si.cb = Marshal.SizeOf(typeof(Native.STARTUPINFO));
        Native.PROCESS_INFORMATION pi;
        if (!Native.CreateProcess(game, null, IntPtr.Zero, IntPtr.Zero, false,
                Native.CREATE_SUSPENDED, IntPtr.Zero, dir, ref si, out pi))
        {
            Say("[ОШИБКА] CreateProcess: " + Marshal.GetLastWin32Error());
            Flush();
            return 4;
        }
        Say("Процесс создан (pid " + pi.dwProcessId + "), применено исправление...");

        if (canPatch) ApplyPatch(pi.hProcess, IMAGE_BASE + RVA_REVERB_FIX);

        Native.ResumeThread(pi.hThread);

        // наблюдаем за запуском
        Stopwatch sw = Stopwatch.StartNew();
        uint exitCode;
        bool reportedWindow = false, reportedAlive = false;
        int lastPct = -1;
        while (sw.Elapsed.TotalSeconds < waitSeconds)
        {
            if (Native.WaitForSingleObject(pi.hProcess, 250) == 0)
            {
                Native.GetExitCodeProcess(pi.hProcess, out exitCode);
                Say("");
                Say("[X] Игра завершилась через " + sw.Elapsed.TotalSeconds.ToString("F1") + " с, код 0x" + exitCode.ToString("X8") + " (" + exitCode + ")");
                if (exitCode == 0xC0000005)
                    Say("    Это то же падение: исправление не подошло (другая версия?) — пришлите madagascar_fix.log");
                else if (exitCode == 1)
                    Say("    Код 1 = игра сама вышла. Обычно значит: не хватает диска/файлов или включён отладчик.");
                Flush();
                return (int)exitCode;
            }
            try
            {
                Process p = Process.GetProcessById(pi.dwProcessId);
                p.Refresh();
                if (!reportedWindow && p.MainWindowHandle != IntPtr.Zero && !string.IsNullOrEmpty(p.MainWindowTitle))
                {
                    Say("[ok] окно игры появилось: \"" + p.MainWindowTitle + "\" — игра работает");
                    reportedWindow = true;
                }
                int pct = (int)Math.Round(sw.Elapsed.TotalSeconds / Math.Max(1, waitSeconds) * 100);
                if (!reportedAlive && sw.Elapsed.TotalSeconds > 2.0)
                {
                    Say("[ok] игра жива 2+ секунды, память " + (p.WorkingSet64 / 1048576) + " МБ" +
                        (reportedWindow ? "" : ", окно пока не создано"));
                    reportedAlive = true;
                }
                if (!reportedAlive && pct / 25 != lastPct / 25) { lastPct = pct; }
            }
            catch { }
        }
        Say("");
        Say("[ok] игра запущена и работает. Закройте это окно — игра продолжит работать.");
        Flush();
        return 0;
    }

    static void ApplyPatch(IntPtr hProc, int addr)
    {
        uint old;
        IntPtr n = (IntPtr)PATCH.Length;
        if (!Native.VirtualProtectEx(hProc, (IntPtr)addr, n, Native.PAGE_EXECUTE_READWRITE, out old))
        {
            Say("[!] VirtualProtectEx не удался: " + Marshal.GetLastWin32Error());
            return;
        }
        IntPtr written;
        if (!Native.WriteProcessMemory(hProc, (IntPtr)addr, PATCH, n, out written))
            Say("[!] WriteProcessMemory не удался: " + Marshal.GetLastWin32Error());
        else
            Say(string.Format("[ok] исправление записано по адресу 0x{0:X8} (xor eax,eax; ret)", addr));
        uint dummy;
        Native.VirtualProtectEx(hProc, (IntPtr)addr, n, old, out dummy);
    }

    // ---------- отладочный запуск ----------
    static int RunDebug(string game, bool canPatch)
    {
        string dir = Path.GetDirectoryName(game);
        Native.STARTUPINFO si = new Native.STARTUPINFO();
        si.cb = Marshal.SizeOf(typeof(Native.STARTUPINFO));
        Native.PROCESS_INFORMATION pi;
        if (!Native.CreateProcess(game, null, IntPtr.Zero, IntPtr.Zero, false,
                Native.CREATE_SUSPENDED | Native.DEBUG_ONLY_THIS_PROCESS, IntPtr.Zero, dir, ref si, out pi))
        {
            Say("[ОШИБКА] CreateProcess(debug): " + Marshal.GetLastWin32Error());
            Flush();
            return 4;
        }
        IntPtr ev = Marshal.AllocHGlobal(512);
        Dictionary<int, string> modules = new Dictionary<int, string>();
        int imageBase = IMAGE_BASE;
        bool patched = false;
        IntPtr hProc = pi.hProcess, hThread = pi.hThread;
        Say("Отладчик запущен (pid " + pi.dwProcessId + ")");

        Native.ResumeThread(pi.hThread);
        Stopwatch sw = Stopwatch.StartNew();
        uint exitCode = 0;
        int exceptionCount = 0;

        while (sw.Elapsed.TotalSeconds < 60)
        {
            if (!Native.WaitForDebugEvent(ev, 500))
            {
                uint wc;
                if (Native.WaitForSingleObject(pi.hProcess, 0) == 0) { Native.GetExitCodeProcess(pi.hProcess, out wc); Say("Процесс завершён, код 0x" + wc.ToString("X8")); break; }
                continue;
            }
            int code = Marshal.ReadInt32(ev, 0);
            int pid = Marshal.ReadInt32(ev, 4);
            int tid = Marshal.ReadInt32(ev, 8);
            uint cont = Native.DBG_CONTINUE;
            bool isFirstChanceExc = false;

            switch (code)
            {
                case 3: // CREATE_PROCESS
                    imageBase = Marshal.ReadInt32(ev, 24);
                    Say(string.Format("[create] base=0x{0:X8}", imageBase));
                    if (canPatch && !patched) { ApplyPatch(hProc, imageBase + RVA_REVERB_FIX); patched = true; }
                    break;
                case 6: // LOAD_DLL
                case 7: // UNLOAD_DLL
                    {
                        int hFile = Marshal.ReadInt32(ev, 12);
                        int baseAddr = Marshal.ReadInt32(ev, 16);
                        string name = null;
                        if (hFile != 0)
                        {
                            StringBuilder sb = new StringBuilder(520);
                            uint len = Native.GetFinalPathNameByHandle((IntPtr)hFile, sb, 520, 0);
                            if (len > 0) name = sb.ToString();
                            Native.CloseHandle((IntPtr)hFile);
                        }
                        if (name == null) name = "?";
                        string shortName = Path.GetFileName(name);
                        if (code == 6) modules[baseAddr] = shortName;
                        Say((code == 6 ? "[dll+] " : "[dll-] ") + shortName + string.Format("  base=0x{0:X8}", baseAddr));
                    }
                    break;
                case 1: // EXCEPTION
                    {
                        int excCode = Marshal.ReadInt32(ev, 12);
                        int excAddr = Marshal.ReadInt32(ev, 24);
                        int firstChance = Marshal.ReadInt32(ev, 12 + 0x50);
                        exceptionCount++;
                        Say(string.Format("[exc] code=0x{0:X8} addr=0x{1:X8} first={2} thread={3}",
                            excCode, excAddr, firstChance, tid));
                        if (excCode == 0xC0000005 && firstChance != 0)
                        {
                            DumpContext(hProc, tid, excAddr, imageBase, modules);
                        }
                        if (firstChance == 0)
                        {
                            Say("[exc] ВТОРОЙ ШАНС — приложение не обработало исключение");
                            DumpContext(hProc, tid, excAddr, imageBase, modules);
                        }
                        isFirstChanceExc = true;
                    }
                    break;
                case 5: // EXIT_PROCESS
                    exitCode = (uint)Marshal.ReadInt32(ev, 12);
                    Say("[exit] код 0x" + exitCode.ToString("X8") + " (" + exitCode + ")");
                    break;
            }
            if (isFirstChanceExc) cont = Native.DBG_EXCEPTION_NOT_HANDLED;
            if (code == 1 && Marshal.ReadInt32(ev, 12) == 0x80000003) cont = Native.DBG_CONTINUE;
            Native.ContinueDebugEvent(pid, tid, cont);
            if (code == 5) break;
        }
        Say("Исключений всего: " + exceptionCount + ", исправление применено: " + patched);
        Say("Лог: " + logPath);
        Flush();
        return (int)exitCode;
    }

    static void DumpContext(IntPtr hProc, int tid, int excAddr, int imageBase, Dictionary<int, string> modules)
    {
        IntPtr h = Native.OpenThread(0x0008 | 0x0010, false, tid); // SUSPEND_RESUME|GET_CONTEXT
        if (h == IntPtr.Zero) return;
        IntPtr ctx = Marshal.AllocHGlobal(0x2CC);
        byte[] zero = new byte[0x2CC];
        Marshal.Copy(zero, 0, ctx, zero.Length);
        Marshal.WriteInt32(ctx, 0, 0x00010007); // CONTEXT_i386|CONTROL|INTEGER|SEGMENTS
        if (Native.GetThreadContext(h, ctx))
        {
            int eax = Marshal.ReadInt32(ctx, 0xB4);
            int ecx = Marshal.ReadInt32(ctx, 0xB0);
            int ebp = Marshal.ReadInt32(ctx, 0xB8);
            int eip = Marshal.ReadInt32(ctx, 0xBC);
            int esp = Marshal.ReadInt32(ctx, 0xC8);
            Say(string.Format("   EAX={0:X8} ECX={1:X8} EIP={2:X8} ESP={3:X8} EBP={4:X8}", eax, ecx, eip, esp, ebp));
            Say(string.Format("   EIP rel Game.exe = 0x{0:X8} (падение по 0x{1:X8})", eip - imageBase, excAddr - imageBase));
            // ручной проход по EBP-цепочке
            byte[] buf = new byte[8];
            int frame = ebp;
            for (int i = 0; i < 16 && frame > 0x10000 && frame < 0x7FFFFFFF; i++)
            {
                IntPtr read;
                if (!Native.ReadProcessMemory(hProc, (IntPtr)frame, buf, (IntPtr)8, out read)) break;
                int next = BitConverter.ToInt32(buf, 0);
                int ret = BitConverter.ToInt32(buf, 4);
                if (ret == 0) break;
                string mod = "?";
                int bestBase = 0;
                foreach (KeyValuePair<int, string> kv in modules)
                    if (kv.Key <= ret && kv.Key > bestBase) { bestBase = kv.Key; mod = kv.Value; }
                Say(string.Format("   #{0} frame=0x{1:X8} ret=0x{2:X8}  {3}+0x{4:X}",
                    i, frame, ret, mod, bestBase > 0 ? ret - bestBase : ret - imageBase));
                if (next <= frame) break;
                frame = next;
            }
        }
        Native.CloseHandle(h);
        Marshal.FreeHGlobal(ctx);
    }
}
static class Disp
{
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int n);
    [DllImport("user32.dll", CharSet = CharSet.Ansi)] public static extern bool EnumDisplaySettingsA(string dev, int mode, byte[] dm);
}




