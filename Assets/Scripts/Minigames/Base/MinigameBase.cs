using System.Collections.Generic;
using UnityEngine;
using RhythmHealth.Data;
using RhythmHealth.Core.Input;

namespace RhythmHealth.Minigames
{
    /// <summary>
    /// Clase abstracta de la cual DEBEN heredar todos los minijuegos (Prefabs).
    /// Define el contrato de comunicación entre el Secuenciador y las animaciones visuales.
    /// </summary>
    public abstract class MinigameBase : MonoBehaviour
    {
        [Header("Configuración Base del Minijuego")]
        public string minigameName = "Minijuego Base";

        public virtual void OnPreLoad() { Debug.Log($"[{minigameName}] Pre-cargando..."); }
        public virtual void OnStart() { Debug.Log($"[{minigameName}] Iniciado."); }
        public virtual void OnCueWarning(PlayerAction expectedPose) { Debug.Log($"[{minigameName}] Aviso de Cue: {expectedPose}"); }

        // --- CUES INSTANTÁNEOS (GOLPES RÁPIDOS) ---
        public abstract void OnCueSuccess(TimingAccuracy accuracy);
        public abstract void OnCueMiss();
        public abstract void OnCueEmpty();

        // --- CUES MANTENIDOS (HOLD POSES) - [NUEVOS] ---
        // Son virtuales para que no sea obligatorio programarlos en minijuegos simples.
        
        /// <summary>El jugador ACERTÓ el inicio de la pose mantenida.</summary>
        public virtual void OnCueHoldStart(TimingAccuracy accuracy) { }

        /// <summary>Se llama frame a frame mientras mantiene. Útil para barras de carga (progress va de 0.0 a 1.0)</summary>
        public virtual void OnCueHoldUpdate(float progress) { }

        /// <summary>El jugador aguantó exitosamente hasta el final del tiempo estipulado.</summary>
        public virtual void OnCueHoldComplete() { }

        /// <summary>El jugador soltó la pose (cambió a otra o a reposo) ANTES de tiempo.</summary>
        public virtual void OnCueHoldDrop() { }

        // --- COMANDOS DINÁMICOS ---
        public virtual void OnCommandWarning(string commandID, List<EventParameter> parameters) { }
        public abstract void ExecuteCommand(string commandID, List<EventParameter> parameters);
        public abstract List<string> GetAvailableCommands();

        // --- Funciones de Utilidad ---
        protected string GetStringParam(string key, List<EventParameter> parameters, string defaultValue = "")
        {
            if (parameters == null) return defaultValue;
            foreach (var p in parameters) if (p.key == key) return p.stringValue;
            return defaultValue;
        }

        protected float GetFloatParam(string key, List<EventParameter> parameters, float defaultValue = 0f)
        {
            if (parameters == null) return defaultValue;
            foreach (var p in parameters) if (p.key == key) return p.floatValue;
            return defaultValue;
        }
        
        protected int GetIntParam(string key, List<EventParameter> parameters, int defaultValue = 0)
        {
            if (parameters == null) return defaultValue;
            foreach (var p in parameters) if (p.key == key) return p.intValue;
            return defaultValue;
        }
    }
}