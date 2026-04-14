using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Collections.Concurrent;
using UnityEngine;

namespace RhythmHealth.Core.Input
{
    /// <summary>
    /// Módulo de bajo nivel. Escucha la red en un hilo separado para no congelar Unity.
    /// </summary>
    public class UDPReceiver : MonoBehaviour
    {
        [Header("Configuración de Red")]
        public int listenPort = 5006;

        // EL BUZÓN SEGURO: Permite que el hilo de red le pase datos al hilo principal
        public ConcurrentQueue<string> messageQueue = new ConcurrentQueue<string>();

        private Thread receiveThread;
        private UdpClient client;
        private bool isListening = false;

        private void Start()
        {
            StartReceiving();
        }

        private void StartReceiving()
        {
            Debug.Log($"<color=#00FF00>➔ Acción detectada por IA</color>");
            isListening = true;
            // Iniciamos el hilo secundario para no congelar Unity
            receiveThread = new Thread(new ThreadStart(ReceiveData));
            receiveThread.IsBackground = true;
            receiveThread.Start();
            Debug.Log($"[UDP] Escuchando a Python en el puerto {listenPort}...");
        }

        private void ReceiveData()
        {
            client = new UdpClient(listenPort);
            IPEndPoint anyIP = new IPEndPoint(IPAddress.Any, 0);

            while (isListening)
            {
                try
                {
                    // Esto detiene el hilo hasta que llegue un mensaje
                    byte[] data = client.Receive(ref anyIP);
                    string text = Encoding.UTF8.GetString(data);
                    
                    // Metemos el mensaje al buzón seguro
                    messageQueue.Enqueue(text);
                }
                catch (ThreadAbortException)
                {
                    // Ignorar este error, es normal al darle "Stop" a Unity.
                }
                catch (SocketException)
                {
                    // Ignorar, ocurre cuando cerramos el puerto a la fuerza.
                }
                catch (Exception e)
                {
                    if (isListening) Debug.LogError($"[UDP Error]: {e.Message}");
                }
            }
        }

        private void OnDestroy()
        {
            // Limpieza vital: Si no hacemos esto, el puerto se queda bloqueado al salir del modo Play
            isListening = false;
            if (client != null) client.Close();
            if (receiveThread != null) receiveThread.Abort();
        }
    }
}