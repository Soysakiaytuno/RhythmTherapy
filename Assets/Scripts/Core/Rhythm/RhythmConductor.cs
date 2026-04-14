using System;
using UnityEngine;

namespace RhythmHealth.Core.Rhythm
{
    /// <summary>
    /// El metrónomo central del juego. Calcula el tiempo exacto basado en el reloj de audio (dspTime).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class RhythmConductor : MonoBehaviour
    {
        // Singleton para fácil acceso desde cualquier minijuego
        public static RhythmConductor Instance { get; private set; }

        [Header("Configuración de la Canción")]
        public float songBPM = 120f;
        public float firstBeatOffset = 0f; // Ajuste si la canción tiene silencio al inicio

        [Header("Estado en Tiempo Real (Solo Lectura)")]
        [SerializeField] private float songPosition; // Posición en segundos
        [SerializeField] private float songPositionInBeats; // Posición en compases (ej: Beat 4.5)
        
        // Evento que se dispara cada vez que pasamos por un beat entero (1, 2, 3...)
        public event Action<int> OnBeatPulse;

        private AudioSource musicSource;
        private float secPerBeat;
        private float dspSongTime;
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

        public void StartSong(float bpm, float offset)
        {
            songBPM = bpm;
            firstBeatOffset = offset;
            
            // Calculamos cuántos segundos dura un solo beat
            secPerBeat = 60f / songBPM;

            // Guardamos el tiempo exacto de la tarjeta de sonido en el que iniciamos
            dspSongTime = (float)AudioSettings.dspTime;

            musicSource.Play();
            isPlaying = true;
            lastBeatFired = -1;
            
            Debug.Log($"[RhythmConductor] Canción iniciada a {songBPM} BPM.");
        }

        public void StopSong()
        {
            musicSource.Stop();
            isPlaying = false;
        }

        private void Update()
        {
            if (!isPlaying) return;

            // Calcular la posición actual restando el tiempo de inicio al tiempo actual del hardware
            songPosition = (float)(AudioSettings.dspTime - dspSongTime) - firstBeatOffset;

            // Convertir los segundos a Beats
            songPositionInBeats = songPosition / secPerBeat;

            // Verificar si cruzamos un nuevo número de beat entero para lanzar el evento
            int currentBeatInt = Mathf.FloorToInt(songPositionInBeats);
            if (currentBeatInt > lastBeatFired && currentBeatInt >= 0)
            {
                lastBeatFired = currentBeatInt;
                OnBeatPulse?.Invoke(currentBeatInt);
            }
        }

        /// <summary>
        /// Devuelve el beat exacto actual (con decimales). Vital para evaluar la precisión de la pose.
        /// </summary>
        public float GetCurrentBeat()
        {
            return songPositionInBeats;
        }
    }
}