using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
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
    static string UrlConfig = "https://github.com/dxsuporte/win-wallpaper/blob/main/client.json?raw=true";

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
                SincronizarSistema();
            }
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
        string clienteId = null;
        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WallpaperApp"))
        {
            if (key != null) clienteId = key.GetValue("Cliente") as string;
        }
        if (string.IsNullOrEmpty(clienteId)) return;

        Directory.CreateDirectory(PastaBase);
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)12288;

        string jsonContent;
        using (WebClient client = new WebClient())
        {
            client.Headers.Add("User-Agent", "DXSuporte-WallpaperApp");
            jsonContent = client.DownloadString(UrlConfig);
        }

        var serializer = new JavaScriptSerializer();
        var dados = serializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(jsonContent);

        if (dados == null || !dados.ContainsKey(clienteId)) return;
        var cfg = dados[clienteId];

        bool isHome = VerificarWindowsHome();

        if (cfg.ContainsKey("wallpaper") && !string.IsNullOrEmpty(cfg["wallpaper"]))
        {
            BaixarArquivo(cfg["wallpaper"], Path.Combine(PastaBase, "wallpaper.jpg"));
        }

        if (!isHome && cfg.ContainsKey("lockscreen") && !string.IsNullOrEmpty(cfg["lockscreen"]))
        {
            string caminhoLock = Path.Combine(PastaBase, "lockscreen.jpg");
            if (BaixarArquivo(cfg["lockscreen"], caminhoLock))
            {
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
        try
        {
            string temp = destino + ".tmp";
            using (WebClient client = new WebClient())
            {
                client.Headers.Add("User-Agent", "DXSuporte-WallpaperApp");
                client.DownloadFile(url, temp);
            }
            if (File.Exists(destino)) File.Delete(destino);
            File.Move(temp, destino);
            return true;
        }
        catch { return false; }
    }
}
