using System;
using UnityEngine;

namespace RhythmHealth.Core.Input
{
    /// <summary>
    /// El Traductor. Corre en el Hilo Principal, lee el buzón del UDPReceiver y despacha eventos de Unity.
    /// </summary>
    [RequireComponent(typeof(UDPReceiver))]
    public class InputManager : MonoBehaviour
    {
        // Evento al que se suscribirán los Minijuegos
        public event Action<PlayerAction> OnInputReceived;
        
        // Exponemos la acción actual por si algún script necesita leerla directamente
        public PlayerAction CurrentAction { get; private set; } = PlayerAction.Reposo;

        private UDPReceiver udpReceiver;

        private void Awake()
        {
            udpReceiver = GetComponent<UDPReceiver>();
            Debug.Log($"<color=#00FF00>➔ Acción detectada por IA: {CurrentAction}</color>");
        }

        private void Update()
        {
            // El Hilo Principal revisa el buzón seguro en cada frame
            while (udpReceiver.messageQueue.TryDequeue(out string rawMessage))
            {
                // 🔴 NUEVO: DEBUG AGRESIVO
                // Esto imprimirá en amarillo cualquier pulso eléctrico que llegue de Python
                Debug.Log($"<color=#FFFF00>[TEST RED] Paquete crudo recibido: '{rawMessage}'</color>");
                
                ProcessMessage(rawMessage);
            }
        }

        private void ProcessMessage(string rawMessage)
        {
            // Quitamos espacios extra que puedan venir de Python
            string cleanMessage = rawMessage.Trim();

            // Convertimos el texto de Python a nuestro Enum fuertemente tipado
            if (Enum.TryParse(cleanMessage, out PlayerAction parsedAction))
            {
                // Solo disparamos el evento si la pose cambió, para no saturar el sistema
                if (parsedAction != CurrentAction)
                {
                    CurrentAction = parsedAction;
                    
                    // Disparamos el evento hacia los minijuegos o el sistema de Ritmo
                    OnInputReceived?.Invoke(CurrentAction);
                    
                    // Debug para verificar que funciona en la consola de Unity
                    Debug.Log($"<color=#00FF00>➔ Acción detectada por IA: {CurrentAction}</color>");
                }
            }
            else
            {
                // Si Python manda configuración (como la lista de cámaras en JSON)
                if (cleanMessage.StartsWith("{") || cleanMessage.StartsWith("["))
                {
                    Debug.Log($"[InputManager] Paquete de configuración recibido: {cleanMessage}");
                    // TODO: Pasar al SettingsManager
                }
                else
                {
                    Debug.LogWarning($"[InputManager] Texto desconocido de Python: {cleanMessage}");
                }
            }
        }
    }
}