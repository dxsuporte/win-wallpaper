using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Web.Script.Serialization;
using Microsoft.Win32;

class Setup
{
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int SystemParametersInfo(int uAction, int uParam, string lpvParam, int fuWinIni);

    static string PastaBase = @"C:\ProgramData\win-wallpaper";
    static string UrlJson = "https://raw.githubusercontent.com/dxsuporte/win-wallpaper/refs/heads/main/client.json";

    static void Main(string[] args)
    {
        if (!IsAdministrator())
        {
            ReiniciarComoAdmin(args);
            return;
        }

        Console.Title = "win-wallpaper - DX Suporte TI";

        if (args.Length > 0 && args[0].ToLower() == "/uninstall")
        {
            Desinstalar();
        }
        else
        {
            Instalar();
        }
    }

    static bool IsAdministrator()
    {
        var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    static void ReiniciarComoAdmin(string[] args)
    {
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = Assembly.GetExecutingAssembly().Location,
                Arguments = string.Join(" ", args),
                Verb = "runas",
                UseShellExecute = true
            };
            Process.Start(psi);
        }
        catch
        {
            Console.WriteLine("[ERRO] Permissao de Administrador negada.");
            Console.ReadKey();
        }
    }

    static void Instalar()
    {
        Console.WriteLine("==================================================");
        Console.WriteLine("        INSTALADOR WIN-WALLPAPER - DX SUPORTE     ");
        Console.WriteLine("==================================================\n");
        Console.WriteLine("Buscando lista de clientes no GitHub...\n");

        try
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)12288;
            string jsonContent;
            using (WebClient client = new WebClient())
            {
                client.Headers.Add("User-Agent", "DXSuporte-Installer");
                jsonContent = client.DownloadString(UrlJson + "?t=" + DateTime.UtcNow.Ticks);
            }

            var serializer = new JavaScriptSerializer();
            var dados = serializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(jsonContent);

            if (dados == null || dados.Count == 0)
            {
                Console.WriteLine("[ERRO] Nenhum cliente encontrado no JSON.");
                Console.ReadKey();
                return;
            }

            var chaves = new List<string>(dados.Keys);
            Console.WriteLine("Clientes disponiveis:");
            for (int i = 0; i < chaves.Count; i++)
            {
                string id = chaves[i];
                string nome = dados[id].ContainsKey("oem_nome") ? dados[id]["oem_nome"] : "";
                Console.WriteLine(string.Format(" [{0}] {1} ({2})", i + 1, id, nome));
            }

            Console.Write("\nDigite o numero do cliente: ");
            string input = Console.ReadLine();
            int escolha;
            if (!int.TryParse(input, out escolha) || escolha < 1 || escolha > chaves.Count)
            {
                Console.WriteLine("\n[ERRO] Opcao invalida.");
                Console.ReadKey();
                return;
            }

            string clienteSelecionado = chaves[escolha - 1];
            Console.WriteLine("\nInstalando para: " + clienteSelecionado + " ...");

            Directory.CreateDirectory(PastaBase);
            ExecutarComando("icacls", "\"" + PastaBase + "\" /grant *S-1-5-32-545:(OI)(CI)M /T /Q");

            string pastaBackup = Path.Combine(PastaBase, "backup_avatar");
            string pastaAvatares = @"C:\ProgramData\Microsoft\User Account Pictures";
            if (!Directory.Exists(pastaBackup) && Directory.Exists(pastaAvatares))
            {
                Directory.CreateDirectory(pastaBackup);
                foreach (string file in Directory.GetFiles(pastaAvatares, "user*.png"))
                {
                    File.Copy(file, Path.Combine(pastaBackup, Path.GetFileName(file)), true);
                }
            }

            string exeDestino = Path.Combine(PastaBase, "win-wallpaper.exe");
            ExtrairRecurso("win-wallpaper.exe", exeDestino);

            string uninstallerDestino = Path.Combine(PastaBase, "uninstall.exe");
            File.Copy(Assembly.GetExecutingAssembly().Location, uninstallerDestino, true);

            using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\WallpaperApp"))
            {
                key.SetValue("Cliente", clienteSelecionado, RegistryValueKind.String);
            }

            using (RegistryKey runKey = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run"))
            {
                runKey.SetValue("WinWallpaperUser", "\"" + exeDestino + "\" /user", RegistryValueKind.String);
            }

            using (RegistryKey uninstKey = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\WinWallpaper"))
            {
                uninstKey.SetValue("DisplayName", "Win-Wallpaper (" + clienteSelecionado + ")", RegistryValueKind.String);
                uninstKey.SetValue("Publisher", "DX Suporte TI", RegistryValueKind.String);
                uninstKey.SetValue("UninstallString", "\"" + uninstallerDestino + "\" /uninstall", RegistryValueKind.String);
                uninstKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
                uninstKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }

            ExecutarComando("schtasks", "/delete /tn \"WinWallpaperSyncLogon\" /f");
            ExecutarComando("schtasks", "/create /tn \"WinWallpaperSync\" /tr \"\\\"" + exeDestino + "\\\"\" /sc onlogon /delay 0000:10 /ru SYSTEM /rl HIGHEST /f");

            Console.WriteLine("Sincronizando imagens e aplicando configuracoes...");
            Process.Start(exeDestino).WaitForExit();
            Process.Start(exeDestino, "/user").WaitForExit();

            Console.WriteLine("\n[OK] Instalacao concluida com sucesso!");
        }
        catch (Exception ex)
        {
            Console.WriteLine("\n[ERRO] Falha durante a instalacao: " + ex.Message);
        }

        Console.WriteLine("Pressione qualquer tecla para sair...");
        Console.ReadKey();
    }

    static void Desinstalar()
    {
        Console.WriteLine("==================================================");
        Console.WriteLine("       DESINSTALADOR WIN-WALLPAPER - DX SUPORTE   ");
        Console.WriteLine("==================================================\n");

        Console.WriteLine("Removendo tarefas agendadas e registros...");
        ExecutarComando("schtasks", "/delete /tn \"WinWallpaperSync\" /f");
        ExecutarComando("schtasks", "/delete /tn \"WinWallpaperSyncLogon\" /f");

        RemoverValorRegistro(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "WinWallpaperUser");
        RemoverValorRegistro(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "UseDefaultTile");
        RemoverChaveRegistro(Registry.LocalMachine, @"SOFTWARE\WallpaperApp");
        RemoverChaveRegistro(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP");
        RemoverChaveRegistro(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation");
        RemoverChaveRegistro(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\WinWallpaper");

        Console.WriteLine("Restaurando avatar padrao do Windows...");
        string pastaBackup = Path.Combine(PastaBase, "backup_avatar");
        string pastaAvatares = @"C:\ProgramData\Microsoft\User Account Pictures";
        if (Directory.Exists(pastaBackup) && Directory.Exists(pastaAvatares))
        {
            foreach (string file in Directory.GetFiles(pastaBackup, "user*.png"))
            {
                try { File.Copy(file, Path.Combine(pastaAvatares, Path.GetFileName(file)), true); } catch { }
            }
        }

        Console.WriteLine("Restaurando papel de parede padrao...");
        string wallPadrao = @"C:\Windows\Web\Wallpaper\Windows\img0.jpg";
        if (File.Exists(wallPadrao))
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
            {
                if (key != null)
                {
                    key.SetValue("WallpaperStyle", "10");
                    key.SetValue("TileWallpaper", "0");
                }
            }
            SystemParametersInfo(0x0014, 0, wallPadrao, 0x01 | 0x02);
        }

        Console.WriteLine("Agendando limpeza da pasta de instalacao...");
        ProcessStartInfo psi = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c timeout /t 2 /nobreak >nul & rmdir /S /Q \"" + PastaBase + "\"",
            WindowStyle = ProcessWindowStyle.Hidden,
            CreateNoWindow = true
        };
        Process.Start(psi);

        Console.WriteLine("\n[OK] Desinstalacao concluida com sucesso!");
        Console.WriteLine("Pressione qualquer tecla para sair...");
        Console.ReadKey();
    }

    static void ExtrairRecurso(string nomeRecurso, string caminhoDestino)
    {
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(nomeRecurso))
        {
            if (stream == null) return;
            using (FileStream fs = new FileStream(caminhoDestino, FileMode.Create))
            {
                stream.CopyTo(fs);
            }
        }
    }

    static void ExecutarComando(string arquivo, string argumentos)
    {
        ProcessStartInfo psi = new ProcessStartInfo
        {
            FileName = arquivo,
            Arguments = argumentos,
            WindowStyle = ProcessWindowStyle.Hidden,
            CreateNoWindow = true
        };
        Process p = Process.Start(psi);
        if (p != null) p.WaitForExit();
    }

    static void RemoverValorRegistro(RegistryKey root, string subKey, string valueName)
    {
        try
        {
            using (RegistryKey key = root.OpenSubKey(subKey, true))
            {
                if (key != null) key.DeleteValue(valueName, false);
            }
        }
        catch { }
    }

    static void RemoverChaveRegistro(RegistryKey root, string subKey)
    {
        try { root.DeleteSubKeyTree(subKey, false); } catch { }
    }
}
