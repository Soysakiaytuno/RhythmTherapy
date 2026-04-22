using System.Collections.Generic;
using UnityEngine;
using RhythmHealth.Core.Input;
using RhythmHealth.Data;

namespace RhythmHealth.Core.Rhythm
{
    public class RhythmEventManager : MonoBehaviour
    {
        [Header("Dependencias")]
        public InputManager inputManager;
        
        [Header("Contenedor Visual (NUEVO)")]
        [Tooltip("Arrastra aquí tu objeto [MINIGAME_CONTAINER] para limpiar los robots viejos")]
        public Transform minigameContainer;
        
        [Header("Ajustes Globales")]
        public float globalMinTolerance = 0.75f;

        private RhythmHealth.Minigames.MinigameBase currentActiveMinigame;
        private BeatmapData currentLevel;
        
        private class RuntimeEvent
        {
            public BeatmapEvent data;
            public bool hasFiredPreWarning = false;
            public bool hasFiredAction = false;
            public bool isCueActive = false; 
            public bool isHolding = false;
            
            public int nextWarningBeatToFire = -999;
            public float nextHoldTickToFire = -999f;
        }

        private List<RuntimeEvent> runtimeEvents = new List<RuntimeEvent>();

        private void Awake()
        {
            if (inputManager == null) inputManager = FindObjectOfType<InputManager>();
        }

        public void LoadLevel(BeatmapData levelData)
        {
            // 1. DESTRUCCIÓN SEGURA: Limpia el minijuego activo antes de perder su memoria
            if (currentActiveMinigame != null) 
            {
                Destroy(currentActiveMinigame.gameObject);
                currentActiveMinigame = null;
            }

            // 2. LIMPIEZA DE CONTENEDOR: Barremos cualquier otro clon escondido
            if (minigameContainer != null)
            {
                foreach (Transform child in minigameContainer)
                {
                    Destroy(child.gameObject);
                }
            }

            currentLevel = levelData;
            runtimeEvents.Clear();
            
            if (currentLevel != null)
            {
                foreach (var ev in currentLevel.events)
                    runtimeEvents.Add(new RuntimeEvent { data = ev });
            }
        }

        private void Update()
        {
            if (RhythmConductor.Instance == null || currentLevel == null) return;
            float currentBeat = RhythmConductor.Instance.GetCurrentBeat();
            if (currentBeat < 0) return; 

            ProcessEvents(currentBeat);
        }

        private void ProcessEvents(float currentBeat)
        {
            foreach (var rEvent in runtimeEvents)
            {
                if (rEvent.data.type != BeatmapEventType.MinigameBlock) continue;

                float warningBeat = rEvent.data.targetBeat - rEvent.data.preWarningBeats;
                if (!rEvent.hasFiredPreWarning && currentBeat >= warningBeat)
                {
                    rEvent.hasFiredPreWarning = true;
                    rEvent.nextWarningBeatToFire = Mathf.CeilToInt(warningBeat);
                    FirePreFunction(rEvent);
                }

                if (rEvent.hasFiredPreWarning && !rEvent.hasFiredAction)
                {
                    if (currentBeat >= rEvent.nextWarningBeatToFire)
                    {
                        int beatsLeft = Mathf.RoundToInt(rEvent.data.targetBeat - rEvent.nextWarningBeatToFire);
                        if (beatsLeft > 0 && currentActiveMinigame != null)
                            currentActiveMinigame.OnBlockBeatWarning(rEvent.data.blockID, beatsLeft, rEvent.data.parameters);
                        rEvent.nextWarningBeatToFire++;
                    }
                }

                if (!rEvent.hasFiredAction && currentBeat >= rEvent.data.targetBeat)
                {
                    rEvent.hasFiredAction = true;
                    FireActionFunction(rEvent);
                }

                if (rEvent.isCueActive && rEvent.data.requiresInput)
                {
                    if (!rEvent.isHolding)
                    {
                        float difference = currentBeat - rEvent.data.targetBeat; 
                        float activeTolerance = Mathf.Max(rEvent.data.tolerance, globalMinTolerance);

                        if (Mathf.Abs(difference) <= activeTolerance)
                        {
                            if (inputManager != null && inputManager.CurrentAction == rEvent.data.expectedPose)
                            {
                                if (rEvent.data.isStretchable)
                                {
                                    rEvent.isHolding = true;
                                    if (currentActiveMinigame != null) currentActiveMinigame.OnCueHoldStart(rEvent.data.blockID, TimingAccuracy.Perfect, rEvent.data.parameters);
                                }
                                else
                                {
                                    rEvent.isCueActive = false;
                                    if (currentActiveMinigame != null) currentActiveMinigame.OnCueSuccess(rEvent.data.blockID, TimingAccuracy.Perfect, rEvent.data.parameters);
                                }
                            }
                        }
                        else if (difference > activeTolerance)
                        {
                            rEvent.isCueActive = false;
                            if (currentActiveMinigame != null) currentActiveMinigame.OnCueMiss(rEvent.data.blockID, rEvent.data.parameters);
                        }
                    }
                    else 
                    {
                        if (inputManager != null && inputManager.CurrentAction != rEvent.data.expectedPose)
                        {
                            rEvent.isHolding = false;
                            rEvent.isCueActive = false;
                            if (currentActiveMinigame != null) currentActiveMinigame.OnCueHoldDrop(rEvent.data.blockID, rEvent.data.parameters);
                        }
                    }
                }

                if (rEvent.isHolding && rEvent.data.isStretchable)
                {
                    if (rEvent.nextHoldTickToFire == -999f) 
                        rEvent.nextHoldTickToFire = Mathf.Round(currentBeat * 2f) / 2f;

                    if (currentBeat >= rEvent.nextHoldTickToFire)
                    {
                        float targetEndBeat = rEvent.data.targetBeat + rEvent.data.lengthInBeats;
                        float beatsLeftToRelease = targetEndBeat - rEvent.nextHoldTickToFire;
                        
                        if (beatsLeftToRelease > 0 && currentActiveMinigame != null)
                            currentActiveMinigame.OnCueHoldTick(rEvent.data.blockID, rEvent.nextHoldTickToFire, beatsLeftToRelease, rEvent.data.parameters);
                        rEvent.nextHoldTickToFire += 0.5f;
                    }

                    float totalDuration = rEvent.data.lengthInBeats;
                    float elapsed = currentBeat - rEvent.data.targetBeat;
                    
                    if (elapsed >= totalDuration)
                    {
                        rEvent.isHolding = false;
                        rEvent.isCueActive = false;
                        if (currentActiveMinigame != null) currentActiveMinigame.OnCueHoldComplete(rEvent.data.blockID, rEvent.data.parameters);
                    }
                    else
                    {
                        float progress = Mathf.Clamp01(elapsed / totalDuration);
                        if (currentActiveMinigame != null) currentActiveMinigame.OnCueHoldUpdate(rEvent.data.blockID, progress, rEvent.data.parameters);
                    }
                }
            }
        }

        private void FirePreFunction(RuntimeEvent rEvent)
        {
            if (rEvent.data.blockID == "SwitchGame")
            {
                if (rEvent.data.minigamePrefab != null)
                {
                    if (currentActiveMinigame != null) Destroy(currentActiveMinigame.gameObject);
                    
                    // SOLUCIÓN: Metemos al clon dentro de la caja fuerte para evitar desorden
                    GameObject go = minigameContainer != null 
                                    ? Instantiate(rEvent.data.minigamePrefab, minigameContainer)
                                    : Instantiate(rEvent.data.minigamePrefab);
                                    
                    currentActiveMinigame = go.GetComponent<RhythmHealth.Minigames.MinigameBase>();
                    if (currentActiveMinigame != null) currentActiveMinigame.OnPreLoad();
                }
            }
            else 
            {
                if (rEvent.data.requiresInput) rEvent.isCueActive = true; 
                if (currentActiveMinigame != null) currentActiveMinigame.OnBlockWarning(rEvent.data.blockID, rEvent.data.parameters);
            }
        }

        private void FireActionFunction(RuntimeEvent rEvent)
        {
            if (rEvent.data.blockID == "SwitchGame")
            {
                if (currentActiveMinigame != null) currentActiveMinigame.OnStart();
            }
            else if (!rEvent.data.requiresInput)
            {
                if (currentActiveMinigame != null) currentActiveMinigame.ExecuteBlock(rEvent.data.blockID, rEvent.data.parameters);
            }
        }
    }
}