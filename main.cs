using System;
using System.Collections.Generic;
using System.Diagnostics;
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

    static void Main(string[] args)
    {
        try
        {
            string wallPath = Path.Combine(PastaBase, "wallpaper.jpg");

            if (args.Length > 0 && args[0].ToLower() == "/now")
            {
                AplicarSeNovo(wallPath);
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

    // Roda na sessao do usuario: aplica somente se a imagem mudou e encerra
    static void AplicarSeNovo(string img)
    {
        if (!File.Exists(img)) return;

        string versao = File.GetLastWriteTimeUtc(img).Ticks.ToString();
        string aplicada = Registry.GetValue(@"HKEY_CURRENT_USER\Software\WallpaperApp", "Aplicado", "") as string;
        if (versao == aplicada) return;

        AtualizarDesktop(img);
        GravarReg(Registry.CurrentUser, @"Software\WallpaperApp", "Aplicado", versao);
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
        string urlConfig = keyApp != null ? keyApp.GetValue("UrlConfig") as string : null;
        if (string.IsNullOrEmpty(clienteId) || string.IsNullOrEmpty(urlConfig)) return;

        Directory.CreateDirectory(PastaBase);
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)12288;

        string wallPath = Path.Combine(PastaBase, "wallpaper.jpg");
        if (File.Exists(wallPath)) AplicarParaTodosUsuarios(wallPath);

        string jsonPath = Path.Combine(PastaBase, "client.json");

        // Espera a rede (importante logo apos o boot)
        for (int i = 0; i < 60; i++)
        {
            if (Baixar(urlConfig, jsonPath) >= 0) break;
            Thread.Sleep(3000);
        }
        if (!File.Exists(jsonPath)) return;

        var dados = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(jsonPath));
        if (dados == null) return;

        if (dados.ContainsKey("config_url") && dados["config_url"] is string)
        {
            string novaUrl = dados["config_url"].ToString();
            if (!string.IsNullOrEmpty(novaUrl) && novaUrl != urlConfig)
                GravarReg(Registry.LocalMachine, @"SOFTWARE\WallpaperApp", "UrlConfig", novaUrl);
        }

        if (!dados.ContainsKey(clienteId) || !(dados[clienteId] is Dictionary<string, object>)) return;
        var cfg = (Dictionary<string, object>)dados[clienteId];

        if (Baixar(ObterTexto(cfg, "wallpaper"), wallPath) == 1)
        {
            AplicarParaTodosUsuarios(wallPath);
            // Aciona a tarefa do usuario para atualizar a tela na hora
            Process.Start(new ProcessStartInfo("schtasks", "/run /tn \"WinWallpaperUser\"") { UseShellExecute = false, CreateNoWindow = true });
        }

        string edicao = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID", "") as string;
        bool isHome = !string.IsNullOrEmpty(edicao) && edicao.IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0;

        string lockPath = Path.Combine(PastaBase, "lockscreen.jpg");
        if (!isHome)
        {
            int resultado = Baixar(ObterTexto(cfg, "lockscreen"), lockPath);
            AplicarTelaBloqueio(lockPath, resultado == 1);
        }

        string avatarPath = Path.Combine(PastaBase, "avatar.png");
        if (Baixar(ObterTexto(cfg, "avatar"), avatarPath) == 1)
        {
            string dirAvatar = @"C:\ProgramData\Microsoft\User Account Pictures";
            foreach (string f in new[] { "user.png", "user-32.png", "user-40.png", "user-48.png", "user-192.png" })
            {
                try { File.Copy(avatarPath, Path.Combine(dirAvatar, f), true); } catch { }
            }
            GravarReg(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "UseDefaultTile", 1);
        }

        string oem = @"SOFTWARE\Microsoft\Windows\CurrentVersion\OEMInformation";
        string nome = ObterTexto(cfg, "oem_nome");
        string sup = ObterTexto(cfg, "oem_suporte");
        string site = ObterTexto(cfg, "oem_site");
        if (!string.IsNullOrEmpty(nome)) GravarReg(Registry.LocalMachine, oem, "Manufacturer", nome);
        if (!string.IsNullOrEmpty(sup)) GravarReg(Registry.LocalMachine, oem, "SupportPhone", sup);
        if (!string.IsNullOrEmpty(site)) GravarReg(Registry.LocalMachine, oem, "SupportURL", site);
    }

    // Usa um nome novo a cada troca, para o Windows nao reaproveitar a imagem em cache
    static void AplicarTelaBloqueio(string origem, bool mudou)
    {
        if (!File.Exists(origem)) return;

        string csp = @"SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP";
        string atual = Registry.GetValue(@"HKEY_LOCAL_MACHINE\" + csp, "LockScreenImagePath", "") as string;

        // Sem alteracao e ja aplicada com nome novo: nao faz nada
        bool aplicada = !string.IsNullOrEmpty(atual) && File.Exists(atual)
            && Path.GetFileName(atual).StartsWith("lockscreen-", StringComparison.OrdinalIgnoreCase);
        if (!mudou && aplicada) return;

        string novo = Path.Combine(PastaBase, "lockscreen-" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".jpg");
        File.Copy(origem, novo, true);

        GravarReg(Registry.LocalMachine, csp, "LockScreenImagePath", novo);
        GravarReg(Registry.LocalMachine, csp, "LockScreenImageUrl", novo);
        GravarReg(Registry.LocalMachine, csp, "LockScreenImageStatus", 1);

        // Apaga as copias antigas
        foreach (string f in Directory.GetFiles(PastaBase, "lockscreen-*.jpg"))
        {
            if (!string.Equals(f, novo, StringComparison.OrdinalIgnoreCase))
                try { File.Delete(f); } catch { }
        }
    }

    static string ObterTexto(Dictionary<string, object> dict, string chave)
    {
        return dict.ContainsKey(chave) && dict[chave] != null ? dict[chave].ToString() : "";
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

    // Retorna: 1 = arquivo novo, 0 = sem alteracao, -1 = falha
    static int Baixar(string url, string destino)
    {
        if (string.IsNullOrEmpty(url)) return -1;
        string temp = destino + ".tmp";
        string arqEtag = destino + ".etag";
        try
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "DXSuporte";
            req.Timeout = 30000;

            // Informa ao GitHub a versao que ja temos
            if (File.Exists(destino) && File.Exists(arqEtag))
                req.Headers[HttpRequestHeader.IfNoneMatch] = File.ReadAllText(arqEtag);

            string etag;
            using (var resp = (HttpWebResponse)req.GetResponse())
            {
                etag = resp.Headers[HttpResponseHeader.ETag];
                using (var origem = resp.GetResponseStream())
                using (var fs = File.Create(temp))
                    origem.CopyTo(fs);
            }

            bool igual = File.Exists(destino) && Hash(destino) == Hash(temp);
            if (igual) File.Delete(temp);
            else
            {
                if (File.Exists(destino)) File.Delete(destino);
                File.Move(temp, destino);
            }

            if (!string.IsNullOrEmpty(etag)) File.WriteAllText(arqEtag, etag);
            return igual ? 0 : 1;
        }
        catch (WebException ex)
        {
            // 304 = nao mudou, nada e baixado
            var resp = ex.Response as HttpWebResponse;
            if (resp != null && resp.StatusCode == HttpStatusCode.NotModified) return 0;
        }
        catch { }

        if (File.Exists(temp)) try { File.Delete(temp); } catch { }
        return -1;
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