using System;
using UnityEngine;

namespace RhythmHealth.Core.Input
{
    /// <summary>
    /// El Traductor. Corre en el Hilo Principal.
    /// AHORA IGNORA MENSAJES VIEJOS PARA EVITAR LAG ACUMULATIVO.
    /// </summary>
    [RequireComponent(typeof(UDPReceiver))]
    public class InputManager : MonoBehaviour
    {
        public event Action<PlayerAction> OnInputReceived;
        
        public PlayerAction CurrentAction { get; private set; } = PlayerAction.Reposo;

        private UDPReceiver udpReceiver;

        private void Awake()
        {
            udpReceiver = GetComponent<UDPReceiver>();
        }

        private void Update()
        {
            bool inputChangedThisFrame = false;
            string latestValidMessage = null;

            // 1. LA MAGIA ANTI-LAG: 
            // Vaciamos el buzón entero a la velocidad de la luz, pero SOLO nos guardamos el último mensaje.
            // Así evitamos procesar poses "viejas" que causan el retraso.
            while (udpReceiver.messageQueue.TryDequeue(out string rawMessage))
            {
                latestValidMessage = rawMessage;
            }

            // 2. Procesamos SOLAMENTE el mensaje más reciente de este frame
            if (latestValidMessage != null)
            {
                string cleanMessage = latestValidMessage.Trim().Replace("\"", "").Replace(" ", "_");
                string lowerMsg = cleanMessage.ToLower();
                
                if (lowerMsg == "neutral" || lowerMsg == "fondo" || lowerMsg == "nada" || lowerMsg == "vacio")
                {
                    cleanMessage = "Reposo";
                }
                else if (lowerMsg == "orquesta_w")
                {
                    cleanMessage = "Pose_W";
                }

                if (Enum.TryParse(cleanMessage, true, out PlayerAction parsedAction))
                {
                    if (parsedAction != CurrentAction)
                    {
                        CurrentAction = parsedAction;
                        inputChangedThisFrame = true;
                    }
                }
                else if (!cleanMessage.StartsWith("{") && !cleanMessage.StartsWith("["))
                {
                    Debug.LogWarning($"<color=#FFA500>[InputManager] Advertencia: No reconozco la pose '{cleanMessage}'.</color>");
                }
            }

            // 3. Simulación de Teclado
            #if UNITY_EDITOR || UNITY_STANDALONE
            PlayerAction kbAction = GetKeyboardAction();
            
            if (kbAction != PlayerAction.Reposo && kbAction != CurrentAction)
            {
                CurrentAction = kbAction;
                inputChangedThisFrame = true;
            }
            else if (CurrentAction != PlayerAction.Reposo && ReleasedAnyKey())
            {
                CurrentAction = PlayerAction.Reposo;
                inputChangedThisFrame = true;
            }
            #endif

            // 4. Disparar el evento instantáneo
            if (inputChangedThisFrame)
            {
                OnInputReceived?.Invoke(CurrentAction);
                Debug.Log($"<color=#00FFFF>➔ Avatar detectó cambio a: {CurrentAction}</color>");
            }
        }

        private PlayerAction GetKeyboardAction()
        {
            if (UnityEngine.Input.GetKey(KeyCode.Space) || UnityEngine.Input.GetKey(KeyCode.W)) return PlayerAction.Pose_W;
            if (UnityEngine.Input.GetKey(KeyCode.T)) return PlayerAction.Pose_T;
            if (UnityEngine.Input.GetKey(KeyCode.Y)) return PlayerAction.Pose_Y;
            if (UnityEngine.Input.GetKey(KeyCode.LeftArrow)) return PlayerAction.Giro_Izq;
            if (UnityEngine.Input.GetKey(KeyCode.RightArrow)) return PlayerAction.Giro_Der;
            return PlayerAction.Reposo;
        }

        private bool ReleasedAnyKey()
        {
            return UnityEngine.Input.GetKeyUp(KeyCode.Space) || 
                   UnityEngine.Input.GetKeyUp(KeyCode.W) || 
                   UnityEngine.Input.GetKeyUp(KeyCode.T) || 
                   UnityEngine.Input.GetKeyUp(KeyCode.Y) || 
                   UnityEngine.Input.GetKeyUp(KeyCode.LeftArrow) || 
                   UnityEngine.Input.GetKeyUp(KeyCode.RightArrow);
        }
    }
}