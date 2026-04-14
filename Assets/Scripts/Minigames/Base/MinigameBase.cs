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
        [Tooltip("Nombre interno del minijuego para depuración")]
        public string minigameName = "Minijuego Base";

        /// <summary>
        /// Se llama cuando el EventManager empieza a pre-cargar este minijuego.
        /// Útil para inicializar variables, bajar telones o preparar modelos antes de que se vea en pantalla.
        /// </summary>
        public virtual void OnPreLoad()
        {
            Debug.Log($"[{minigameName}] Pre-cargando...");
        }

        /// <summary>
        /// Se llama en el momento exacto en que este minijuego se vuelve el principal en pantalla.
        /// </summary>
        public virtual void OnStart()
        {
            Debug.Log($"[{minigameName}] Iniciado.");
        }

        /// <summary>
        /// El EventManager avisa que se acerca el momento de hacer una pose.
        /// El minijuego debe mostrar un aviso visual o sonoro al paciente (Ej: Grito de pirata).
        /// </summary>
        /// <param name="expectedPose">La pose que se le pedirá al jugador.</param>
        public virtual void OnCueWarning(PlayerAction expectedPose)
        {
            Debug.Log($"[{minigameName}] Aviso de Cue: {expectedPose}");
        }

        /// <summary>
        /// El paciente hizo la pose correctamente a tiempo.
        /// </summary>
        /// <param name="accuracy">Nivel de precisión (Perfect, Good, Barely).</param>
        public abstract void OnCueSuccess(TimingAccuracy accuracy);

        /// <summary>
        /// El paciente NO hizo la pose o se le pasó el tiempo.
        /// </summary>
        public abstract void OnCueMiss();

        /// <summary>
        /// El paciente hizo la pose correcta, pero demasiado pronto (Spamming).
        /// </summary>
        public abstract void OnCueEmpty();

        /// <summary>
        /// El EventManager avisa que un comando dinámico personalizado está por ejecutarse.
        /// </summary>
        public virtual void OnCommandWarning(string commandID, List<EventParameter> parameters)
        {
            // Opcional: Preparar animación anticipada.
        }

        /// <summary>
        /// Ejecuta un comando dinámico definido en el Editor de Niveles.
        /// </summary>
        public abstract void ExecuteCommand(string commandID, List<EventParameter> parameters);

        /// <summary>
        /// Devuelve una lista de todos los comandos (Strings) que este minijuego es capaz de ejecutar.
        /// Esto es CRUCIAL para que el Editor de Unity pueda poblar los menús desplegables automáticamente.
        /// </summary>
        public abstract List<string> GetAvailableCommands();

        // --- Funciones de Utilidad para procesar EventParameters fácilmente ---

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