using System;
using System.Collections.Generic;
using UnityEngine;
using RhythmHealth.Core.Input;

namespace RhythmHealth.Data
{
    public enum BeatmapEventType 
    { 
        LoadMinigame, 
        ActionCue, 
        CustomCommand,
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
        public float preWarningBeats;
        
        [Header("Duración Visual (UX y Lógica)")]
        public float lengthInBeats = 0.5f;
        public bool isStretchable = false;
        
        public BeatmapEventType type;

        [Header("Configuración: Load Minigame")]
        public GameObject minigamePrefab;

        [Header("Configuración: Action Cue (Pose)")]
        public PlayerAction expectedPose;
        public float tolerance = 0.3f;

        [Header("Configuración: Custom Command")]
        public string commandID;
        public List<EventParameter> parameters;

        [Header("Configuración: System (BPM / Volumen)")]
        public float systemTargetValue;
    }

    [CreateAssetMenu(fileName = "Nivel_Nuevo", menuName = "Rhythm Health/Crear Nivel (Beatmap)")]
    public class BeatmapData : ScriptableObject
    {
        [Header("Info Base de la Canción (Inicio)")]
        public string songTitle = "Nueva Canción";
        public AudioClip musicClip;
        public float bpm = 120f;
        public float firstBeatOffset = 0f;

        [Header("Coreografía")]
        public List<BeatmapEvent> events = new List<BeatmapEvent>();
    }
}