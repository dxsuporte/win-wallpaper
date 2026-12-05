using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

class Program
{
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int SystemParametersInfo(int uAction, int uParam, string lpvParam, int fuWinIni);

    static string PastaBase = @"C:\ProgramData\win-wallpaper";
    static string UrlConfig = "https://raw.githubusercontent.com/dxsuporte/win-wallpaper/refs/heads/main/client.json";

    static void Main(string[] args)
    {
        try
        {
            string wallPath = Path.Combine(PastaBase, "wallpaper.jpg");

            if (args.Length > 0 && args[0].ToLower() == "/now")
            {
                if (File.Exists(wallPath)) AtualizarDesktop(wallPath);
                return;
            }

            if (args.Length > 0 && args[0].ToLower() == "/refresh")
            {
                AguardarEAplicarNaTela(wallPath);
                return;
            }

            bool criada;
            using (var mutex = new Mutex(true, @"Global\WinWallpaperMutex", out criada))
            {
                if (criada) Sincronizar();
            }
        }
        catch { }
    }

    static void AguardarEAplicarNaTela(string img)
    {
        if (File.Exists(img)) AtualizarDesktop(img);

        DateTime dataInicial = File.Exists(img) ? File.GetLastWriteTimeUtc(img) : DateTime.MinValue;

        // Aguarda até 60s caso o SYSTEM baixe uma imagem nova logo após reiniciar
        for (int i = 0; i < 30; i++)
        {
            Thread.Sleep(2000);
            if (File.Exists(img) && File.GetLastWriteTimeUtc(img) > dataInicial)
            {
                AtualizarDesktop(img);
                break;
            }
        }
    }

    static void AtualizarDesktop(string img)
    {
        GravarReg(Registry.CurrentUser, @"Control Panel\Desktop", "WallpaperStyle", "10");
        GravarReg(Registry.CurrentUser, @"Control Panel\Desktop", "TileWallpaper", "0");
        SystemParametersInfo(0x0014, 0, img, 0x03);
    }

    static void Sincronizar()
    {
        var keyApp = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WallpaperApp");
        string clienteId = keyApp != null ? keyApp.GetValue("Cliente") as string : null;
        if (string.IsNullOrEmpty(clienteId)) return;

        Directory.CreateDirectory(PastaBase);
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)12288;

        string wallPath = Path.Combine(PastaBase, "wallpaper.jpg");
        if (File.Exists(wallPath)) AplicarParaTodosUsuarios(wallPath);

        if (!AguardarInternet()) return;

        string jsonPath = Path.Combine(PastaBase, "client.json");
        BaixarSeMudou(UrlConfig, jsonPath);
        if (!File.Exists(jsonPath)) return;

        var dados = new JavaScriptSerializer().Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(jsonPath));
        if (dados == null || !dados.ContainsKey(clienteId)) return;
        var cfg = dados[clienteId];

        if (cfg.ContainsKey("wallpaper") && BaixarSeMudou(cfg["wallpaper"], wallPath))
        {
            AplicarParaTodosUsuarios(wallPath);
        }

        string edicao = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID", "") as string;
        bool isHome = !string.IsNullOrEmpty(edicao) && edicao.IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0;

        string lockPath = Path.Combine(PastaBase, "lockscreen.jpg");
        if (!isHome && cfg.ContainsKey("lockscreen") && BaixarSeMudou(cfg["lockscreen"], lockPath))
        {
            string csp = @"SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP";
            GravarReg(Registry.LocalMachine, csp, "LockScreenImagePath", lockPath);
            GravarReg(Registry.LocalMachine, csp, "LockScreenImageUrl", lockPath);
            GravarReg(Registry.LocalMachine, csp, "LockScreenImageStatus", 1);
        }

        string avatarPath = Path.Combine(PastaBase, "avatar.png");
        if (cfg.ContainsKey("avatar") && BaixarSeMudou(cfg["avatar"], avatarPath))
        {
            string dirAvatar = @"C:\ProgramData\Microsoft\User Account Pictures";
            foreach (string f in new[] { "user.png", "user-32.png", "user-40.png", "user-48.png", "user-192.png" })
            {
                try { File.Copy(avatarPath, Path.Combine(dirAvatar, f), true); } catch { }
            }
            GravarReg(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "UseDefaultTile", 1);
        }

        string oem = @"SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation";
        if (cfg.ContainsKey("oem_nome") && !string.IsNullOrEmpty(cfg["oem_nome"])) GravarReg(Registry.LocalMachine, oem, "Manufacturer", cfg["oem_nome"]);
        if (cfg.ContainsKey("oem_suporte") && !string.IsNullOrEmpty(cfg["oem_suporte"])) GravarReg(Registry.LocalMachine, oem, "SupportPhone", cfg["oem_suporte"]);
        if (cfg.ContainsKey("oem_site") && !string.IsNullOrEmpty(cfg["oem_site"])) GravarReg(Registry.LocalMachine, oem, "SupportURL", cfg["oem_site"]);
    }

    static void AplicarParaTodosUsuarios(string wallPath)
    {
        foreach (string sid in Registry.Users.GetSubKeyNames())
        {
            if ((sid.StartsWith("S-1-5-21-") && !sid.EndsWith("_Classes")) || sid == ".DEFAULT")
            {
                GravarReg(Registry.Users, sid + @"\Control Panel\Desktop", "Wallpaper", wallPath);
                GravarReg(Registry.Users, sid + @"\Control Panel\Desktop", "WallpaperStyle", "10");
                GravarReg(Registry.Users, sid + @"\Control Panel\Desktop", "TileWallpaper", "0");
            }
        }
    }

    static bool AguardarInternet()
    {
        for (int i = 0; i < 15; i++)
        {
            try
            {
                using (var wc = new WebClient())
                {
                    wc.Headers.Add("User-Agent", "DXSuporte");
                    wc.DownloadString(UrlConfig + "?p=" + DateTime.UtcNow.Ticks);
                    return true;
                }
            }
            catch { Thread.Sleep(3000); }
        }
        return false;
    }

    static bool BaixarSeMudou(string url, string destino)
    {
        if (string.IsNullOrEmpty(url)) return false;
        string temp = destino + ".tmp";
        try
        {
            using (var wc = new WebClient())
            {
                wc.Headers.Add("User-Agent", "DXSuporte");
                wc.DownloadFile(url + (url.Contains("?") ? "&" : "?") + "v=" + DateTime.UtcNow.Ticks, temp);
            }

            if (File.Exists(destino) && Hash(destino) == Hash(temp))
            {
                File.Delete(temp);
                return false;
            }

            if (File.Exists(destino)) File.Delete(destino);
            File.Move(temp, destino);
            return true;
        }
        catch
        {
            if (File.Exists(temp)) try { File.Delete(temp); } catch { }
            return false;
        }
    }

    static string Hash(string arq)
    {
        using (var sha = new SHA256Managed())
        using (var fs = File.OpenRead(arq))
            return BitConverter.ToString(sha.ComputeHash(fs));
    }

    static void GravarReg(RegistryKey raiz, string sub, string nome, object valor)
    {
        try
        {
            using (var k = raiz.CreateSubKey(sub))
                if (k != null) k.SetValue(nome, valor, valor is int ? RegistryValueKind.DWord : RegistryValueKind.String);
        }
        catch { }
    }
}
