using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

class Program
{
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int SystemParametersInfo(int uAction, int uParam, string lpvParam, int fuWinIni);

    private const int SPI_SETDESKWALLPAPER = 0x0014;
    private const int SPIF_UPDATEINIFILE = 0x01;
    private const int SPIF_SENDCHANGE = 0x02;

    static string PastaBase = @"C:\ProgramData\win-wallpaper";
    static string UrlConfig = "https://raw.githubusercontent.com/dxsuporte/win-wallpaper/refs/heads/main/client.json";

    static void Main(string[] args)
    {
        try
        {
            if (args.Length > 0 && args[0].ToLower() == "/user")
            {
                AplicarWallpaperUsuario();
            }
            else
            {
                // Impede que duas sincronizações rodem ao mesmo tempo
                bool criadaNova;
                using (Mutex mutex = new Mutex(true, @"Global\WinWallpaperSyncMutex", out criadaNova))
                {
                    if (!criadaNova) return;
                    SincronizarSistema();
                }
            }
        }
        catch (Exception ex)
        {
            GravarLog("Erro geral: " + ex.Message);
        }
    }

    static void GravarLog(string msg)
    {
        try
        {
            Directory.CreateDirectory(PastaBase);
            string caminhoLog = Path.Combine(PastaBase, "sync.log");
            if (File.Exists(caminhoLog) && new FileInfo(caminhoLog).Length > 102400)
            {
                File.Delete(caminhoLog);
            }
            File.AppendAllText(caminhoLog, DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss") + " - " + msg + Environment.NewLine);
        }
        catch { }
    }

    static void AplicarWallpaperUsuario()
    {
        string caminhoWallpaper = Path.Combine(PastaBase, "wallpaper.jpg");
        if (File.Exists(caminhoWallpaper))
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
            {
                if (key != null)
                {
                    key.SetValue("WallpaperStyle", "10");
                    key.SetValue("TileWallpaper", "0");
                }
            }
            SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, caminhoWallpaper, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        }
    }

    static void SincronizarSistema()
    {
        GravarLog("Iniciando sincronizacao...");

        string clienteId = null;
        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WallpaperApp"))
        {
            if (key != null) clienteId = key.GetValue("Cliente") as string;
        }
        if (string.IsNullOrEmpty(clienteId))
        {
            GravarLog("ClienteId nao encontrado no Registro.");
            return;
        }

        Directory.CreateDirectory(PastaBase);
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)12288;

        if (!AguardarInternet())
        {
            GravarLog("Sem acesso ao GitHub apos aguardar rede.");
            return;
        }

        string caminhoJson = Path.Combine(PastaBase, "client.json");
        BaixarArquivo(UrlConfig, caminhoJson);

        if (!File.Exists(caminhoJson))
        {
            GravarLog("Falha ao obter client.json.");
            return;
        }

        string jsonContent = File.ReadAllText(caminhoJson);
        var serializer = new JavaScriptSerializer();
        var dados = serializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(jsonContent);

        if (dados == null || !dados.ContainsKey(clienteId))
        {
            GravarLog("Cliente nao encontrado no JSON: " + clienteId);
            return;
        }
        var cfg = dados[clienteId];

        bool isHome = VerificarWindowsHome();

        if (cfg.ContainsKey("wallpaper") && !string.IsNullOrEmpty(cfg["wallpaper"]))
        {
            string caminhoWall = Path.Combine(PastaBase, "wallpaper.jpg");
            if (BaixarArquivo(cfg["wallpaper"], caminhoWall))
            {
                GravarLog("Novo wallpaper baixado. Atualizando registro dos usuarios...");
                AtualizarRegistroUsuariosLogados(caminhoWall);
                DispararAplicacaoUsuarioAgora();
            }
            else
            {
                GravarLog("Wallpaper sem alteracoes.");
            }
        }

        if (!isHome && cfg.ContainsKey("lockscreen") && !string.IsNullOrEmpty(cfg["lockscreen"]))
        {
            string caminhoLock = Path.Combine(PastaBase, "lockscreen.jpg");
            if (BaixarArquivo(cfg["lockscreen"], caminhoLock))
            {
                GravarLog("Nova lockscreen baixada.");
                using (RegistryKey csp = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP"))
                {
                    csp.SetValue("LockScreenImagePath", caminhoLock, RegistryValueKind.String);
                    csp.SetValue("LockScreenImageUrl", caminhoLock, RegistryValueKind.String);
                    csp.SetValue("LockScreenImageStatus", 1, RegistryValueKind.DWord);
                }
            }
        }

        if (cfg.ContainsKey("avatar") && !string.IsNullOrEmpty(cfg["avatar"]))
        {
            string caminhoAvatar = Path.Combine(PastaBase, "avatar.png");
            if (BaixarArquivo(cfg["avatar"], caminhoAvatar))
            {
                GravarLog("Novo avatar baixado.");
                string pastaAvatares = @"C:\ProgramData\Microsoft\User Account Pictures";
                if (Directory.Exists(pastaAvatares))
                {
                    string[] arquivos = { "user.png", "user-32.png", "user-40.png", "user-48.png", "user-192.png" };
                    foreach (string arq in arquivos)
                    {
                        try { File.Copy(caminhoAvatar, Path.Combine(pastaAvatares, arq), true); } catch { }
                    }
                    using (RegistryKey pol = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer"))
                    {
                        pol.SetValue("UseDefaultTile", 1, RegistryValueKind.DWord);
                    }
                }
            }
        }

        if ((cfg.ContainsKey("oem_nome") && !string.IsNullOrEmpty(cfg["oem_nome"])) ||
            (cfg.ContainsKey("oem_suporte") && !string.IsNullOrEmpty(cfg["oem_suporte"])) ||
            (cfg.ContainsKey("oem_site") && !string.IsNullOrEmpty(cfg["oem_site"])))
        {
            using (RegistryKey oem = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation"))
            {
                if (cfg.ContainsKey("oem_nome") && !string.IsNullOrEmpty(cfg["oem_nome"]))
                    oem.SetValue("Manufacturer", cfg["oem_nome"], RegistryValueKind.String);
                if (cfg.ContainsKey("oem_suporte") && !string.IsNullOrEmpty(cfg["oem_suporte"]))
                    oem.SetValue("SupportPhone", cfg["oem_suporte"], RegistryValueKind.String);
                if (cfg.ContainsKey("oem_site") && !string.IsNullOrEmpty(cfg["oem_site"]))
                    oem.SetValue("SupportURL", cfg["oem_site"], RegistryValueKind.String);
            }
        }
    }

    static bool AguardarInternet()
    {
        for (int i = 0; i < 20; i++)
        {
            try
            {
                using (WebClient wc = new WebClient())
                {
                    wc.Headers.Add("User-Agent", "DXSuporte-WallpaperApp");
                    wc.DownloadString(UrlConfig + "?ping=" + DateTime.UtcNow.Ticks);
                    return true;
                }
            }
            catch
            {
                Thread.Sleep(3000);
            }
        }
        return false;
    }

    static bool VerificarWindowsHome()
    {
        try
        {
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            {
                string edition = key.GetValue("EditionID") as string;
                if (!string.IsNullOrEmpty(edition) && edition.IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
        }
        catch { }
        return false;
    }

    static bool BaixarArquivo(string url, string destino)
    {
        string temp = destino + ".tmp";
        for (int tentativa = 1; tentativa <= 3; tentativa++)
        {
            try
            {
                string separador = url.Contains("?") ? "&" : "?";
                string urlSemCache = url + separador + "v=" + DateTime.UtcNow.Ticks;

                using (WebClient client = new WebClient())
                {
                    client.Headers.Add("User-Agent", "DXSuporte-WallpaperApp");
                    client.Headers.Add("Cache-Control", "no-cache, no-store");
                    client.DownloadFile(urlSemCache, temp);
                }

                if (File.Exists(destino))
                {
                    if (CalcularHash(destino) == CalcularHash(temp))
                    {
                        File.Delete(temp);
                        return false;
                    }
                    File.Delete(destino);
                }

                File.Move(temp, destino);
                return true;
            }
            catch (Exception ex)
            {
                if (File.Exists(temp)) try { File.Delete(temp); } catch { }
                if (tentativa == 3)
                {
                    GravarLog("Erro ao baixar (" + Path.GetFileName(destino) + "): " + ex.Message);
                }
                else
                {
                    Thread.Sleep(2000);
                }
            }
        }
        return false;
    }

    static string CalcularHash(string caminhoArquivo)
    {
        using (var sha256 = new SHA256Managed())
        using (var stream = File.OpenRead(caminhoArquivo))
        {
            byte[] hash = sha256.ComputeHash(stream);
            return BitConverter.ToString(hash).Replace("-", "");
        }
    }

    static void AtualizarRegistroUsuariosLogados(string caminhoWallpaper)
    {
        try
        {
            foreach (string sid in Registry.Users.GetSubKeyNames())
            {
                if (sid.StartsWith("S-1-5-21-") && !sid.EndsWith("_Classes"))
                {
                    using (RegistryKey desktop = Registry.Users.OpenSubKey(sid + @"\Control Panel\Desktop", true))
                    {
                        if (desktop != null)
                        {
                            desktop.SetValue("Wallpaper", caminhoWallpaper, RegistryValueKind.String);
                            desktop.SetValue("WallpaperStyle", "10", RegistryValueKind.String);
                            desktop.SetValue("TileWallpaper", "0", RegistryValueKind.String);
                        }
                    }
                }
            }
        }
        catch { }
    }

    static void DispararAplicacaoUsuarioAgora()
    {
        try
        {
            if (Process.GetProcessesByName("explorer").Length == 0) return;

            string exePath = Assembly.GetExecutingAssembly().Location;
            string taskName = "WinWallpaperApplyNow";

            ExecutarOculto("schtasks", "/create /tn \"" + taskName + "\" /tr \"\\\"" + exePath + "\\\" /user\" /sc once /st 00:00 /ru \"INTERACTIVE\" /f");
            ExecutarOculto("schtasks", "/run /tn \"" + taskName + "\"");

            Thread.Sleep(2000);
            ExecutarOculto("schtasks", "/delete /tn \"" + taskName + "\" /f");
        }
        catch { }
    }

    static void ExecutarOculto(string arquivo, string argumentos)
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
}
