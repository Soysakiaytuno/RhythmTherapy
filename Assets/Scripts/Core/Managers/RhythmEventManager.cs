using System.Collections.Generic;
using UnityEngine;
using RhythmHealth.Data;
using RhythmHealth.Core.Input;

namespace RhythmHealth.Core.Rhythm
{
    /// <summary>
    /// Lee el BeatmapData, vigila el metrónomo y ejecuta los eventos en el momento exacto.
    /// Actualizado con soporte para "Hold" (Mantenimiento de Poses).
    /// </summary>
    public class RhythmEventManager : MonoBehaviour
    {
        [Header("Dependencias")]
        public InputManager inputManager;
        
        private BeatmapData currentLevel;
        
        private class RuntimeEvent
        {
            public BeatmapEvent data;
            public bool hasFiredPreWarning = false;
            public bool hasFiredAction = false;
            public bool isCueActive = false; 
            public bool isHolding = false; // NUEVO: Estado de mantenimiento activo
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

        public void LoadLevelData(BeatmapData levelData)
        {
            currentLevel = levelData;
            runtimeEvents.Clear();

            foreach (var ev in currentLevel.events)
            {
                runtimeEvents.Add(new RuntimeEvent { data = ev });
            }

            Debug.Log($"[EventManager] Nivel '{currentLevel.songTitle}' cargado.");
        }

        private void Update()
        {
            if (currentLevel == null || RhythmConductor.Instance == null) return;

            float currentBeat = RhythmConductor.Instance.GetCurrentBeat();

            foreach (var rEvent in runtimeEvents)
            {
                // 1. PRE-FUNCIÓN (Aviso)
                float preWarningTime = rEvent.data.targetBeat - rEvent.data.preWarningBeats;
                if (!rEvent.hasFiredPreWarning && currentBeat >= preWarningTime)
                {
                    rEvent.hasFiredPreWarning = true;
                    FirePreFunction(rEvent);
                }

                // 2. ACCIÓN PRINCIPAL
                if (!rEvent.hasFiredAction && currentBeat >= rEvent.data.targetBeat)
                {
                    rEvent.hasFiredAction = true;
                    FireActionFunction(rEvent);
                }

                // 3. CUES NO RESPONDIDOS (Miss)
                if (rEvent.isCueActive && rEvent.data.type == BeatmapEventType.ActionCue)
                {
                    float expirationTime = rEvent.data.targetBeat + rEvent.data.tolerance;
                    if (currentBeat > expirationTime)
                    {
                        rEvent.isCueActive = false;
                        ResolveCue(TimingAccuracy.Miss, rEvent.data);
                    }
                }

                // 4. NUEVO: CUES EN MANTENIMIENTO (Hold)
                if (rEvent.isHolding)
                {
                    float holdEndTime = rEvent.data.targetBeat + rEvent.data.lengthInBeats;
                    float progress = Mathf.Clamp01((currentBeat - rEvent.data.targetBeat) / rEvent.data.lengthInBeats);
                    
                    // Actualizamos visualmente la barra de progreso
                    UpdateHoldCue(progress, rEvent.data);

                    // Si el jugador llegó a la meta sin soltar
                    if (currentBeat >= holdEndTime)
                    {
                        rEvent.isHolding = false;
                        CompleteHoldCue(rEvent.data);
                    }
                }
            }
        }

        private void FirePreFunction(RuntimeEvent rEvent)
        {
            switch (rEvent.data.type)
            {
                case BeatmapEventType.LoadMinigame:
                    // TODO: Instanciar prefab
                    break;
                case BeatmapEventType.ActionCue:
                    rEvent.isCueActive = true; 
                    // TODO: Enviar OnCueWarning al MinigameBase
                    break;
                case BeatmapEventType.CustomCommand:
                    // TODO: Enviar OnCommandWarning al MinigameBase
                    break;
            }
        }

        private void FireActionFunction(RuntimeEvent rEvent)
        {
            // LoadMinigame y CustomCommand se ejecutan aquí. ActionCue espera al Input.
        }

        /// <summary>
        /// Escucha al InputManager (Python).
        /// </summary>
        private void HandlePlayerInput(PlayerAction action)
        {
            if (currentLevel == null) return;
            
            float currentBeat = RhythmConductor.Instance.GetCurrentBeat();

            foreach (var rEvent in runtimeEvents)
            {
                // A) EL JUGADOR DA EL GOLPE INICIAL
                if (rEvent.isCueActive && rEvent.data.type == BeatmapEventType.ActionCue)
                {
                    if (action != rEvent.data.expectedPose) continue;

                    float diff = Mathf.Abs(currentBeat - rEvent.data.targetBeat);

                    if (diff <= rEvent.data.tolerance)
                    {
                        TimingAccuracy acc = (diff <= rEvent.data.tolerance * 0.3f) ? TimingAccuracy.Perfect : 
                                             (diff <= rEvent.data.tolerance * 0.7f) ? TimingAccuracy.Good : 
                                             TimingAccuracy.Barely;
                        
                        rEvent.isCueActive = false; 

                        // NUEVA BIFURCACIÓN: ¿Es un golpe o un mantenimiento?
                        if (rEvent.data.isStretchable)
                        {
                            rEvent.isHolding = true;
                            StartHoldCue(acc, rEvent.data);
                        }
                        else
                        {
                            ResolveCue(acc, rEvent.data);
                        }
                    }
                    else if (currentBeat < rEvent.data.targetBeat - rEvent.data.tolerance)
                    {
                        // Spamming
                        rEvent.isCueActive = false;
                        ResolveCue(TimingAccuracy.Empty, rEvent.data);
                    }
                }
                // B) EL JUGADOR YA ESTABA MANTENIENDO, PERO CAMBIA DE POSE
                else if (rEvent.isHolding)
                {
                    // Si mientras debía mantener, hace otra pose o se va a Reposo...
                    if (action != rEvent.data.expectedPose)
                    {
                        rEvent.isHolding = false;
                        DropHoldCue(rEvent.data);
                    }
                }
            }
        }

        // --- ENLACES AL MINIJUEGO VISUAL (Mocks por ahora) ---

        private void ResolveCue(TimingAccuracy result, BeatmapEvent cueData)
        {
            Debug.Log($"<color=#00FF00>[HIT CUE] {cueData.expectedPose} -> {result}</color>");
            // TODO: Llamar a OnCueSuccess / OnCueMiss
        }

        private void StartHoldCue(TimingAccuracy result, BeatmapEvent cueData)
        {
            Debug.Log($"<color=#00FFFF>[HOLD START] {cueData.expectedPose} iniciada con {result}. ¡Mantén por {cueData.lengthInBeats} beats!</color>");
            // TODO: Llamar a OnCueHoldStart
        }

        private void UpdateHoldCue(float progress, BeatmapEvent cueData)
        {
            // Se actualiza frame a frame (progress 0.0 -> 1.0)
            // TODO: Llamar a OnCueHoldUpdate
        }

        private void CompleteHoldCue(BeatmapEvent cueData)
        {
            Debug.Log($"<color=#00FFFF>[HOLD COMPLETE] ¡{cueData.expectedPose} mantenida con éxito!</color>");
            // TODO: Llamar a OnCueHoldComplete
        }

        private void DropHoldCue(BeatmapEvent cueData)
        {
            Debug.Log($"<color=#FF0000>[HOLD DROP] La pose {cueData.expectedPose} se soltó antes de tiempo.</color>");
            // TODO: Llamar a OnCueHoldDrop
        }
    }
}