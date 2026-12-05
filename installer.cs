using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

class Setup
{
    static void Main()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "win-wallpaper-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            ExtrairRecurso("win-wallpaper.exe", Path.Combine(tempDir, "win-wallpaper.exe"));
            ExtrairRecurso("install.bat", Path.Combine(tempDir, "install.bat"));
            ExtrairRecurso("uninstall.bat", Path.Combine(tempDir, "uninstall.bat"));

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = "cmd.exe";
            psi.Arguments = "/c \"\"" + Path.Combine(tempDir, "install.bat") + "\"\"";
            psi.WorkingDirectory = tempDir;
            psi.Verb = "runas"; // Pede permissao de Administrador automaticamente
            psi.UseShellExecute = true;

            Process proc = Process.Start(psi);
            if (proc != null) proc.WaitForExit();
        }
        catch (Exception ex)
        {
            Console.WriteLine("Erro ao iniciar instalador: " + ex.Message);
            Console.ReadKey();
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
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
}
