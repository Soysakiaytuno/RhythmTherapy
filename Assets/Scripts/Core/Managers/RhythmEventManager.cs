using System.Collections.Generic;
using UnityEngine;
using RhythmHealth.Data;
using RhythmHealth.Core.Input;

namespace RhythmHealth.Core.Rhythm
{
    /// <summary>
    /// Lee el BeatmapData, vigila el metrónomo y ejecuta los eventos en el momento exacto.
    /// </summary>
    public class RhythmEventManager : MonoBehaviour
    {
        [Header("Dependencias")]
        public InputManager inputManager;
        
        // El nivel que estamos jugando actualmente
        private BeatmapData currentLevel;
        
        // Usamos una clase interna para rastrear qué eventos ya se dispararon (para no repetirlos)
        private class RuntimeEvent
        {
            public BeatmapEvent data;
            public bool hasFiredPreWarning = false;
            public bool hasFiredAction = false;
            public bool isCueActive = false; // Solo para ActionCues
        }

        private List<RuntimeEvent> runtimeEvents = new List<RuntimeEvent>();

        private void OnEnable()
        {
            if (inputManager != null)
                inputManager.OnInputReceived += HandlePlayerInput;
        }

        private void OnDisable()
        {
            if (inputManager != null)
                inputManager.OnInputReceived -= HandlePlayerInput;
        }

        /// <summary>
        /// Se llama desde el GameManager al iniciar un nivel.
        /// </summary>
        public void LoadLevelData(BeatmapData levelData)
        {
            currentLevel = levelData;
            runtimeEvents.Clear();

            // Creamos copias de estado para no modificar el ScriptableObject original
            foreach (var ev in currentLevel.events)
            {
                runtimeEvents.Add(new RuntimeEvent { data = ev });
            }

            Debug.Log($"[EventManager] Nivel '{currentLevel.songTitle}' cargado con {runtimeEvents.Count} eventos.");
        }

        private void Update()
        {
            if (currentLevel == null || RhythmConductor.Instance == null) return;

            float currentBeat = RhythmConductor.Instance.GetCurrentBeat();

            foreach (var rEvent in runtimeEvents)
            {
                // 1. Evaluar PRE-FUNCIÓN (Aviso)
                float preWarningTime = rEvent.data.targetBeat - rEvent.data.preWarningBeats;
                if (!rEvent.hasFiredPreWarning && currentBeat >= preWarningTime)
                {
                    rEvent.hasFiredPreWarning = true;
                    FirePreFunction(rEvent);
                }

                // 2. Evaluar ACCIÓN PRINCIPAL (Ejecución)
                if (!rEvent.hasFiredAction && currentBeat >= rEvent.data.targetBeat)
                {
                    rEvent.hasFiredAction = true;
                    FireActionFunction(rEvent);
                }

                // 3. Evaluar CUES EXPIRADOS (Miss)
                if (rEvent.isCueActive && rEvent.data.type == BeatmapEventType.ActionCue)
                {
                    float expirationTime = rEvent.data.targetBeat + rEvent.data.tolerance;
                    if (currentBeat > expirationTime)
                    {
                        rEvent.isCueActive = false;
                        ResolveCue(TimingAccuracy.Miss, rEvent.data);
                    }
                }
            }
        }

        private void FirePreFunction(RuntimeEvent rEvent)
        {
            switch (rEvent.data.type)
            {
                case BeatmapEventType.LoadMinigame:
                    Debug.Log($"[PRE-LOAD] Instanciando prefab invisible: {rEvent.data.minigamePrefab?.name}");
                    // TODO: Llamar al MinigameLoader para pre-cargar
                    break;
                case BeatmapEventType.ActionCue:
                    rEvent.isCueActive = true; // Nace el "Fantasma" que evalúa el input
                    Debug.Log($"[PRE-CUE] ¡Aviso! Prepárate para: {rEvent.data.expectedPose}");
                    // TODO: Llamar a MinigameBase.OnCueWarning
                    break;
                case BeatmapEventType.CustomCommand:
                    Debug.Log($"[PRE-CMD] Aviso de comando: {rEvent.data.commandID}");
                    // TODO: Llamar a MinigameBase.OnCommandWarning
                    break;
            }
        }

        private void FireActionFunction(RuntimeEvent rEvent)
        {
            switch (rEvent.data.type)
            {
                case BeatmapEventType.LoadMinigame:
                    Debug.Log($"[ACTION] Mostrando Minijuego nuevo y destruyendo el viejo.");
                    // TODO: Llamar al MinigameLoader para hacer el switch visible
                    break;
                case BeatmapEventType.CustomCommand:
                    Debug.Log($"[ACTION] Ejecutando comando: {rEvent.data.commandID}");
                    // TODO: Llamar a MinigameBase.ExecuteCommand
                    break;
                case BeatmapEventType.ActionCue:
                    // El ActionCue no hace nada en este frame exacto, 
                    // simplemente se queda esperando el Input del jugador en HandlePlayerInput()
                    break;
            }
        }

        /// <summary>
        /// Escucha al InputManager (Python). Si hay un Cue activo, lo evalúa.
        /// </summary>
        private void HandlePlayerInput(PlayerAction action)
        {
            float currentBeat = RhythmConductor.Instance.GetCurrentBeat();

            foreach (var rEvent in runtimeEvents)
            {
                if (rEvent.isCueActive && rEvent.data.type == BeatmapEventType.ActionCue)
                {
                    // Si la pose no es la esperada, la ignoramos.
                    if (action != rEvent.data.expectedPose) continue;

                    // El jugador hizo la pose. ¿En qué momento la hizo?
                    float diff = Mathf.Abs(currentBeat - rEvent.data.targetBeat);

                    if (diff <= rEvent.data.tolerance)
                    {
                        // ¡Acierto dentro de la ventana de tolerancia!
                        TimingAccuracy acc = (diff <= rEvent.data.tolerance * 0.3f) ? TimingAccuracy.Perfect : 
                                             (diff <= rEvent.data.tolerance * 0.7f) ? TimingAccuracy.Good : 
                                             TimingAccuracy.Barely;
                        
                        rEvent.isCueActive = false; // Matamos el Cue
                        ResolveCue(acc, rEvent.data);
                    }
                    else if (currentBeat < rEvent.data.targetBeat - rEvent.data.tolerance)
                    {
                        // Lo hizo después del Pre-Warning pero ANTES de la ventana de acierto (SPAM)
                        rEvent.isCueActive = false;
                        ResolveCue(TimingAccuracy.Empty, rEvent.data);
                    }
                }
            }
        }

        private void ResolveCue(TimingAccuracy result, BeatmapEvent cueData)
        {
            Debug.Log($"<color=#00FFFF>[RESULTADO CUE] {cueData.expectedPose} evaluada como: {result}</color>");
            // TODO: Enviar el resultado al MinigameBase instanciado para que reaccione.
        }
    }
}