using System.Collections.Generic;
using UnityEngine;
using RhythmHealth.Core.Input;
using RhythmHealth.Data;
using RhythmHealth.Core.Rhythm; 

namespace RhythmHealth.Minigames
{
    [System.Serializable]
    public struct BlockParamDef
    {
        public enum Type { String, Float, Int }
        public string key;
        public string name;
        public Type type;
    }

    public struct MinigameBlockDef
    {
        public string blockID;          
        public string displayName;      
        public bool hasDuration;        
        public bool demandsInput;       
        public PlayerAction forcedPose; 
        
        public List<BlockParamDef> expectedParameters; 
    }

    public abstract class MinigameBase : MonoBehaviour
    {
        [Header("Configuración Base")]
        public string minigameName = "Minijuego Base";

        [Header("Margen Visual (Solo Editor)")]
        public bool showScreenMargin = true;
        public float cameraOrthographicSize = 5f;

        [Header("Pruebas y Metrónomo de Respaldo")]
        public float previewBPM = 130f; 
        private bool useFallbackMetronome = false;
        private float fallbackTimer = 0f;
        private int fallbackBeatCount = 0; 

        public abstract List<MinigameBlockDef> GetAvailableBlocks();

        public virtual void OnPreLoad() { }
        public virtual void OnStart() { }

        // =========================================================
        // SISTEMA UNIFICADO DE LATIDOS Y ACCIONES
        // =========================================================
        
        public virtual void OnBeatPulse(int currentBeat) { }
        
        // NUEVO: Permite al minijuego reaccionar a poses libres del jugador en cualquier momento
        public virtual void OnPlayerAction(PlayerAction action) { }

        protected virtual void Start()
        {
            if (Application.isPlaying)
            {
                // 1. Conexión al Ritmo
                RhythmConductor conductor = RhythmConductor.Instance;
                if (conductor == null) conductor = FindObjectOfType<RhythmConductor>();

                if (conductor != null)
                {
                    conductor.OnBeatPulse += OnBeatPulse;
                }
                else
                {
                    useFallbackMetronome = true;
                    fallbackBeatCount = 0; 
                    Debug.LogWarning($"[{gameObject.name}] RhythmConductor no encontrado. Usando metrónomo interno.");
                }

                // 2. Conexión al Input Manager para escuchar Poses Libres
                InputManager inputManager = FindObjectOfType<InputManager>();
                if (inputManager != null)
                {
                    inputManager.OnInputReceived += OnPlayerAction;
                }
            }
        }

        protected virtual void Update()
        {
            if (useFallbackMetronome && Application.isPlaying)
            {
                fallbackTimer += Time.deltaTime;
                float secPerBeat = 60f / previewBPM;
                if (fallbackTimer >= secPerBeat)
                {
                    fallbackTimer %= secPerBeat;
                    fallbackBeatCount++; 
                    OnBeatPulse(fallbackBeatCount); 
                }
            }
        }

        protected virtual void OnDestroy()
        {
            if (Application.isPlaying)
            {
                RhythmConductor conductor = RhythmConductor.Instance;
                if (conductor == null) conductor = FindObjectOfType<RhythmConductor>();
                if (conductor != null) conductor.OnBeatPulse -= OnBeatPulse;

                InputManager inputManager = FindObjectOfType<InputManager>();
                if (inputManager != null) inputManager.OnInputReceived -= OnPlayerAction;
            }

            #if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorUpdate;
            #endif
        }
        
        // =========================================================
        // CICLO DE VIDA ESPECÍFICO DEL EDITOR (PREVIEW)
        // =========================================================
        public virtual void OnPreviewStart() 
        { 
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorUpdate;
            UnityEditor.EditorApplication.update += EditorUpdate;
            lastEditorTime = UnityEditor.EditorApplication.timeSinceStartup;
            editorBeatTimer = 0f;
            editorBeatCount = 0; 
            #endif
        }

        public virtual void OnPreviewStop() 
        { 
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorUpdate;
            #endif
        }

        // --- MOTOR INTERNO DEL EDITOR ---
        #if UNITY_EDITOR
        private double lastEditorTime;
        private float editorBeatTimer = 0f;
        private int editorBeatCount = 0; 
        
        private void EditorUpdate()
        {
            if (this == null) 
            {
                UnityEditor.EditorApplication.update -= EditorUpdate;
                return;
            }

            if (Application.isPlaying) return;
            
            double currentTime = UnityEditor.EditorApplication.timeSinceStartup;
            float dt = (float)(currentTime - lastEditorTime);
            lastEditorTime = currentTime;
            
            editorBeatTimer += dt;
            float secPerBeat = 60f / previewBPM;
            
            if (editorBeatTimer >= secPerBeat)
            {
                editorBeatTimer %= secPerBeat; 
                editorBeatCount++; 
                OnBeatPulse(editorBeatCount); 
            }

            EditorUpdateLoop(dt);
        }

        protected virtual void EditorUpdateLoop(float dt) { }
        #endif

        // =========================================================
        // MÉTODOS DE RITMO
        // =========================================================
        public virtual void OnBlockWarning(string blockID, List<EventParameter> parameters) { }
        public virtual void OnBlockBeatWarning(string blockID, int beatsLeftToHit, List<EventParameter> parameters) { }
        public virtual void ExecuteBlock(string blockID, List<EventParameter> parameters) { }
        public virtual void OnCueSuccess(string blockID, TimingAccuracy accuracy, List<EventParameter> parameters) { }
        public virtual void OnCueMiss(string blockID, List<EventParameter> parameters) { }
        public virtual void OnCueEmpty(string blockID, List<EventParameter> parameters) { }
        public virtual void OnCueHoldStart(string blockID, TimingAccuracy accuracy, List<EventParameter> parameters) { }
        public virtual void OnCueHoldTick(string blockID, float currentTickBeat, float beatsLeftToRelease, List<EventParameter> parameters) { }
        public virtual void OnCueHoldUpdate(string blockID, float progress, List<EventParameter> parameters) { }
        public virtual void OnCueHoldComplete(string blockID, List<EventParameter> parameters) { }
        public virtual void OnCueHoldDrop(string blockID, List<EventParameter> parameters) { }

        // =========================================================
        // HERRAMIENTAS DE EDITOR (GIZMOS)
        // =========================================================
        #if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!showScreenMargin) return;

            float aspect = 16f / 9f;
            float height = cameraOrthographicSize * 2f;
            float width = height * aspect;

            Vector3 center = transform.position;
            Vector3 size = new Vector3(width, height, 0.1f);

            Color oldColor = Gizmos.color;
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(center, size);
            Gizmos.color = new Color(0f, 1f, 0f, 0.05f);
            Gizmos.DrawCube(center, size);
            Gizmos.color = oldColor;
        }
        #endif
    }
}