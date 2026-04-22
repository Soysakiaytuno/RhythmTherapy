using System;
using UnityEngine;

namespace RhythmHealth.Core.Rhythm
{
    /// <summary>
    /// El metrónomo central del juego. 
    /// CORREGIDO: Reseteo forzoso de tiempo para evitar "ghost frames" al reiniciar niveles.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class RhythmConductor : MonoBehaviour
    {
        public static RhythmConductor Instance { get; private set; }

        [Header("Configuración de la Canción")]
        public float songBPM = 120f;
        public float firstBeatOffset = 0f; 

        [Header("Estado en Tiempo Real (Solo Lectura)")]
        [SerializeField] private float songPositionInBeats; 
        
        public event Action<int> OnBeatPulse;

        private AudioSource musicSource;
        private float secPerBeat;
        private int lastBeatFired = -1;
        private bool isPlaying = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this.gameObject);
                return;
            }
            Instance = this;
            musicSource = GetComponent<AudioSource>();
        }

        public void StartSong(Data.BeatmapData levelData)
        {
            if (levelData == null || levelData.musicClip == null) return;

            // 1. FORZAR LIMPIEZA DEL FANTASMA ANTERIOR
            musicSource.Stop();
            musicSource.time = 0f;
            songPositionInBeats = 0f;

            songBPM = levelData.bpm;
            firstBeatOffset = levelData.firstBeatOffset;
            musicSource.clip = levelData.musicClip; 

            secPerBeat = 60f / songBPM;

            musicSource.Play(); 
            isPlaying = true;
            lastBeatFired = -1;
        }

        public void StopSong()
        {
            musicSource.Stop();
            isPlaying = false;
        }

        private void Update()
        {
            if (!isPlaying || !musicSource.isPlaying) return;

            float offsetSeconds = firstBeatOffset / 1000f;
            songPositionInBeats = (musicSource.time - offsetSeconds) / secPerBeat;

            int currentBeatInt = Mathf.FloorToInt(songPositionInBeats);
            if (currentBeatInt > lastBeatFired && currentBeatInt >= 0)
            {
                lastBeatFired = currentBeatInt;
                OnBeatPulse?.Invoke(currentBeatInt);
            }
        }

        public float GetCurrentBeat()
        {
            return songPositionInBeats;
        }
    }
}