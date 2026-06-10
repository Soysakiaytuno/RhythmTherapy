using UnityEngine;
using System.Diagnostics;
using System.IO;

namespace RhythmHealth.Core
{
    /// <summary>
    /// Arranca y detiene automáticamente el servidor de Python.
    /// INCLUYE LIMPIEZA DE PROCESOS ZOMBIE PARA PREVENIR EL [WinError 10048].
    /// </summary>
    public class BackendLauncher : MonoBehaviour
    {
        [Header("Configuración")]
        [Tooltip("Mantenlo en false para poder ver la ventana de la cámara de OpenCV y los logs de Keras.")]
        public bool ocultarConsola = false;
        
        [Header("Modo de Ejecución")]
        [Tooltip("Activa esto si ya convertiste app.py a app.exe con PyInstaller.")]
        public bool usarEjecutable = false;
        public string nombreEjecutable = "app.exe";
        
        public string pythonCommand = "python";

        private Process pythonProcess;

        private void Start()
        {
            // 1. ANTES DE NADA: Matar cualquier proceso fantasma de la sesión anterior
            KillZombieProcesses();
            
            // 2. Ahora sí, iniciar limpios
            LaunchPythonBackend();
        }

        private void KillZombieProcesses()
        {
            try
            {
                // Si usamos el .exe, el proceso se llama "app". Si usamos el script, se llama "python".
                string targetProcessName = usarEjecutable ? Path.GetFileNameWithoutExtension(nombreEjecutable) : "python";
                Process[] zombies = Process.GetProcessesByName(targetProcessName);
                int zombiesKilled = 0;

                foreach (Process p in zombies)
                {
                    p.Kill();
                    zombiesKilled++;
                }

                if (zombiesKilled > 0)
                {
                    UnityEngine.Debug.Log($"<b>[BackendLauncher]</b> 🧹 Se limpiaron {zombiesKilled} procesos 'zombie' ({targetProcessName}).");
                }
            }
            catch 
            {
                // Ignoramos si no tenemos permisos para matar algún proceso ajeno
            }
        }

        private void LaunchPythonBackend()
        {
            try
            {
                string backendPath = Path.GetFullPath(Path.Combine(Application.streamingAssetsPath, "PythonBackend"));

                if (!Directory.Exists(backendPath))
                {
                    UnityEngine.Debug.LogError($"<b>[BackendLauncher]</b> ❌ La carpeta NO EXISTE: {backendPath}");
                    return;
                }

                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.WorkingDirectory = backendPath; 
                
                if (usarEjecutable)
                {
                    // Ejecutamos app.exe directamente, sin comandos extra
                    startInfo.FileName = Path.Combine(backendPath, nombreEjecutable);
                    startInfo.Arguments = ""; 
                    UnityEngine.Debug.LogWarning($"<b>[BackendLauncher]</b> ⚠️ Ejecutando archivo compilado: {nombreEjecutable}. Si modificaste app.py, los cambios NO se verán hasta que vuelvas a compilar el .exe.");
                }
                else
                {
                    // Ejecutamos mediante Python interpretado
                    startInfo.FileName = pythonCommand;
                    startInfo.Arguments = "app.py";
                }
                
                // Ejecución silenciosa y nativa
                if (ocultarConsola)
                {
                    startInfo.Arguments += " --headless";
                    startInfo.UseShellExecute = false; 
                    startInfo.CreateNoWindow = true; 
                }
                else
                {
                    startInfo.UseShellExecute = true;
                    startInfo.WindowStyle = ProcessWindowStyle.Normal;
                }

                pythonProcess = Process.Start(startInfo);
                UnityEngine.Debug.Log("<b>[BackendLauncher]</b> ✅ Servidor Python iniciado en segundo plano exitosamente.");
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogError($"<b>[BackendLauncher]</b> ❌ Fallo al ejecutar Python: {e.Message}");
            }
        }

        private void OnApplicationQuit()
        {
            if (pythonProcess != null && !pythonProcess.HasExited)
            {
                UnityEngine.Debug.Log("<b>[BackendLauncher]</b> 🛑 Cerrando servidor Python...");
                try 
                {
                    pythonProcess.Kill();
                    pythonProcess.Dispose();
                } 
                catch { } 
            }
            
            // Por doble seguridad al cerrar Unity
            KillZombieProcesses();
        }
    }
}