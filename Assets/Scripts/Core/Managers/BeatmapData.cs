using System;
using System.Collections.Generic;
using UnityEngine;
using RhythmHealth.Core.Input;

namespace RhythmHealth.Data
{
    // REDUCIDO: Ahora solo existen Bloques de Minijuego o Cambios de Sistema
    public enum BeatmapEventType 
    { 
        MinigameBlock, 
        ChangeBPM,
        ChangeVolume
    }

    public enum TimingAccuracy { Perfect, Good, Barely, Miss, Empty }

    [Serializable]
    public struct EventParameter
    {
        public string key;
        public string stringValue;
        public float floatValue;
        public int intValue;
    }

    [Serializable]
    public class BeatmapEvent
    {
        [Header("Tiempos del Evento")]
        public float targetBeat;
        public float preWarningBeats = 1f;
        
        [Header("Duración Visual (UX y Lógica)")]
        public float lengthInBeats = 0.5f;
        public bool isStretchable = false;
        
        public BeatmapEventType type;

        [Header("Configuración del Bloque (Minigame)")]
        public GameObject minigamePrefab; // ¿A qué minijuego pertenece este bloque?
        public string blockID;            // ¿Qué función específica es? (Ej: "SwitchGame" o "Action_HoldW")
        
        // --- Variables Automáticas (Controladas por el Minijuego) ---
        public bool requiresInput = false;
        public PlayerAction expectedPose;
        public float tolerance = 0.3f;
        public List<EventParameter> parameters;

        [Header("Configuración: System (BPM / Volumen)")]
        public float systemTargetValue;
    }

    [CreateAssetMenu(fileName = "Nivel_Nuevo", menuName = "Rhythm Health/Crear Nivel (Beatmap)")]
    public class BeatmapData : ScriptableObject
    {
        [Header("Info Base de la Canción")]
        public string songTitle = "Nueva Canción";
        public AudioClip musicClip;
        public float bpm = 120f;
        public float firstBeatOffset = 0f;

        [Header("Coreografía")]
        public List<BeatmapEvent> events = new List<BeatmapEvent>();
    }
}