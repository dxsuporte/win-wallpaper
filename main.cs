using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

class Setup
{
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int SystemParametersInfo(int uAction, int uParam, string lpvParam, int fuWinIni);

    [DllImport("user32.dll")]
    private static extern bool LockWorkStation();

    static string PastaBase = @"C:\ProgramData\win-wallpaper";

    static void Main(string[] args)
    {
        if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = Assembly.GetExecutingAssembly().Location,
                    Arguments = string.Join(" ", args),
                    Verb = "runas",
                    UseShellExecute = true
                });
            }
            catch { }
            return;
        }

        Console.Title = "win-wallpaper - DX Suporte TI";
        if (args.Length > 0 && args[0].ToLower() == "/uninstall") Desinstalar();
        else Instalar();
    }

    static void Instalar()
    {
        Console.WriteLine("=== INSTALADOR WIN-WALLPAPER - DX SUPORTE ===\n");
        try
        {
            string urlInicial;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("config.txt"))
            using (var r = new StreamReader(s))
                urlInicial = r.ReadToEnd().Trim();

            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)12288;

            string json;
            using (var wc = new WebClient())
            {
                wc.Headers.Add("User-Agent", "DXSuporte-Installer");
                json = wc.DownloadString(urlInicial + "?t=" + DateTime.UtcNow.Ticks);
            }

            var dados = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            if (dados == null) throw new Exception("JSON invalido.");

            string urlFinal = urlInicial;
            if (dados.ContainsKey("config_url") && dados["config_url"] is string && !string.IsNullOrEmpty(dados["config_url"].ToString()))
                urlFinal = dados["config_url"].ToString();

            var chaves = new List<string>();
            foreach (var item in dados)
                if (item.Value is Dictionary<string, object>) chaves.Add(item.Key);

            if (chaves.Count == 0) throw new Exception("Nenhum cliente encontrado.");

            for (int i = 0; i < chaves.Count; i++)
            {
                var info = (Dictionary<string, object>)dados[chaves[i]];
                string nome = info.ContainsKey("oem_nome") && info["oem_nome"] != null ? info["oem_nome"].ToString() : "";
                Console.WriteLine(string.Format("  [{0}] {1} ({2})", i + 1, chaves[i], nome));
            }

            Console.Write("\nDigite o numero do cliente: ");
            int escolha;
            if (!int.TryParse(Console.ReadLine(), out escolha) || escolha < 1 || escolha > chaves.Count)
                throw new Exception("Opcao invalida.");

            string cliente = chaves[escolha - 1];
            Console.WriteLine("\nInstalando para: " + cliente + " ...");

            Directory.CreateDirectory(PastaBase);

            string pastaBkp = Path.Combine(PastaBase, "backup_avatar");
            string pastaAvatares = @"C:\ProgramData\Microsoft\User Account Pictures";
            if (!Directory.Exists(pastaBkp) && Directory.Exists(pastaAvatares))
            {
                Directory.CreateDirectory(pastaBkp);
                foreach (string f in Directory.GetFiles(pastaAvatares, "user*.png"))
                    File.Copy(f, Path.Combine(pastaBkp, Path.GetFileName(f)), true);
            }

            // Encerra a versao antiga antes de sobrescrever o exe
            EncerrarPrograma();

            string exe = Path.Combine(PastaBase, "win-wallpaper.exe");
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("win-wallpaper.exe"))
            using (FileStream fs = new FileStream(exe, FileMode.Create))
                s.CopyTo(fs);

            string uninst = Path.Combine(PastaBase, "uninstall.exe");
            File.Copy(Assembly.GetExecutingAssembly().Location, uninst, true);

            GravarReg(@"SOFTWARE\WallpaperApp", "Cliente", cliente);
            GravarReg(@"SOFTWARE\WallpaperApp", "UrlConfig", urlFinal);

            // Remove a inicializacao em segundo plano das versoes anteriores
            RemoverInicializacao();

            string regUninst = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\WinWallpaper";
            GravarReg(regUninst, "DisplayName", "Win-Wallpaper (" + cliente + ")");
            GravarReg(regUninst, "Publisher", "DX Suporte TI");
            GravarReg(regUninst, "UninstallString", "\"" + uninst + "\" /uninstall");
            GravarReg(regUninst, "NoModify", 1);
            GravarReg(regUninst, "NoRepair", 1);

            Executar("schtasks", "/delete /tn \"WinWallpaperSyncLogon\" /f");
            // Usuarios (qualquer conta logada): aplica a imagem na tela e encerra
            CriarTarefa("WinWallpaperUser", exe, "/now", @"<GroupId>S-1-5-32-545</GroupId>
      <RunLevel>LeastPrivilege</RunLevel>", "");
            // SYSTEM: verifica o GitHub e encerra
            CriarTarefa("WinWallpaperSync", exe, "", @"<UserId>S-1-5-18</UserId>
      <RunLevel>HighestAvailable</RunLevel>", "<BootTrigger />");

            Process.Start(exe).WaitForExit();
            Executar("schtasks", "/run /tn \"WinWallpaperUser\"");

            Console.WriteLine("\n[OK] Instalacao concluida!");
            Console.WriteLine("\nAVISO: a tela sera bloqueada para o Windows carregar a nova imagem.");
            Console.WriteLine("Salve seus trabalhos. Depois, entre novamente com sua senha ou PIN.");
            Console.WriteLine("\nPressione uma tecla para bloquear a tela e concluir...");
            Console.ReadKey(true);
            LockWorkStation();
            return;
        }
        catch (Exception ex)
        {
            Console.WriteLine("\n[ERRO] " + ex.Message);
        }
        Console.ReadKey();
    }

    static void Desinstalar()
    {
        Console.WriteLine("=== DESINSTALADOR WIN-WALLPAPER ===\n");

        Executar("schtasks", "/delete /tn \"WinWallpaperSync\" /f");
        Executar("schtasks", "/delete /tn \"WinWallpaperSyncLogon\" /f");
        Executar("schtasks", "/delete /tn \"WinWallpaperUser\" /f");
        EncerrarPrograma();

        RemoverInicializacao();
        try { Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", true).DeleteValue("UseDefaultTile", false); } catch { }

        foreach (string chave in new[] {
            @"SOFTWARE\WallpaperApp",
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP",
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation",
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\WinWallpaper"
        })
        {
            try { Registry.LocalMachine.DeleteSubKeyTree(chave, false); } catch { }
        }

        string pastaBkp = Path.Combine(PastaBase, "backup_avatar");
        string pastaAvatares = @"C:\ProgramData\Microsoft\User Account Pictures";
        if (Directory.Exists(pastaBkp) && Directory.Exists(pastaAvatares))
        {
            foreach (string f in Directory.GetFiles(pastaBkp, "user*.png"))
                try { File.Copy(f, Path.Combine(pastaAvatares, Path.GetFileName(f)), true); } catch { }
        }

        string wallPadrao = @"C:\Windows\Web\Wallpaper\Windows\img0.jpg";
        if (File.Exists(wallPadrao))
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
                {
                    k.SetValue("WallpaperStyle", "10");
                    k.SetValue("TileWallpaper", "0");
                }
                SystemParametersInfo(0x0014, 0, wallPadrao, 0x03);
            }
            catch { }
        }

        Console.WriteLine("[OK] Desinstalacao concluida!");
        Console.ReadKey();

        // Apaga a pasta somente depois da tecla, para o uninstall.exe ja ter fechado
        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c timeout /t 2 /nobreak >nul & rmdir /S /Q \"" + PastaBase + "\"",
            WindowStyle = ProcessWindowStyle.Hidden,
            CreateNoWindow = true
        });
    }

    static void RemoverInicializacao()
    {
        try { Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true).DeleteValue("WinWallpaperUser", false); } catch { }
    }

    static void EncerrarPrograma()
    {
        Executar("taskkill", "/f /im win-wallpaper.exe");
        System.Threading.Thread.Sleep(1000);
    }

    static void CriarTarefa(string nome, string exe, string argumentos, string principal, string gatilhoBoot)
    {
        string xml = @"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <Triggers>
    " + gatilhoBoot + @"
    <LogonTrigger />
    <TimeTrigger>
      <Repetition><Interval>PT15M</Interval></Repetition>
      <StartBoundary>2020-01-01T00:00:00</StartBoundary>
    </TimeTrigger>
  </Triggers>
  <Principals>
    <Principal id=""Author"">
      " + principal + @"
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <StartWhenAvailable>true</StartWhenAvailable>
    <ExecutionTimeLimit>PT10M</ExecutionTimeLimit>
  </Settings>
  <Actions Context=""Author"">
    <Exec><Command>" + exe + @"</Command>" + (argumentos == "" ? "" : "<Arguments>" + argumentos + "</Arguments>") + @"</Exec>
  </Actions>
</Task>";

        string arq = Path.Combine(Path.GetTempPath(), "win-wallpaper-task.xml");
        File.WriteAllText(arq, xml, Encoding.Unicode);

        var p = Process.Start(new ProcessStartInfo
        {
            FileName = "schtasks",
            Arguments = "/create /tn \"" + nome + "\" /xml \"" + arq + "\" /f",
            UseShellExecute = false,
            CreateNoWindow = true
        });
        p.WaitForExit();
        File.Delete(arq);

        if (p.ExitCode != 0) throw new Exception("Falha ao criar a tarefa agendada.");
    }

    static void GravarReg(string sub, string nome, object valor)
    {
        using (var k = Registry.LocalMachine.CreateSubKey(sub))
            k.SetValue(nome, valor, valor is int ? RegistryValueKind.DWord : RegistryValueKind.String);
    }

    static void Executar(string arq, string args)
    {
        var p = Process.Start(new ProcessStartInfo { FileName = arq, Arguments = args, WindowStyle = ProcessWindowStyle.Hidden, CreateNoWindow = true });
        if (p != null) p.WaitForExit();
    }
}