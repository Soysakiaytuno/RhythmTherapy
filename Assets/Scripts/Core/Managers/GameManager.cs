using UnityEngine;
using RhythmHealth.Core.Rhythm;
using RhythmHealth.Data;
using RhythmHealth.UI;

namespace RhythmHealth.Core
{
    /// <summary>
    /// El Cerebro Central. Controla en qué estado está el juego y coordina a los demás gestores.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("Gestores Conectados")]
        public UIManager uiManager;
        public LevelManager levelManager;
        public RhythmConductor conductor;
        public RhythmEventManager eventManager;

        [Header("Contenedor de Escenario")]
        [Tooltip("Aquí se instanciarán los minijuegos visualmente")]
        public Transform minigameContainer;

        private void Start()
        {
            // 1. Cargamos los niveles de la carpeta
            levelManager.LoadLevels();
            
            // 2. Inicializamos la UI pasándole la lista de niveles
            uiManager.Initialize(this, levelManager.GetLevels());
            
            // 3. Mostramos el menú principal al arrancar
            uiManager.ShowMainMenu();
        }

        public void StartLevel(BeatmapData level)
        {
            Debug.Log($"[GameManager] Iniciando nivel: {level.songTitle}");

            // Limpiamos cualquier minijuego viejo que haya quedado en pantalla
            foreach (Transform child in minigameContainer) 
            {
                Destroy(child.gameObject);
            }

            // Cambiamos la interfaz a modo "Jugando"
            uiManager.ShowHUD();

            // Cargamos la coreografía en el juez de eventos
            eventManager.LoadLevel(level);

            // ¡Que suene la música!
            conductor.StartSong(level);
        }

        private void Update()
        {
            // Verificamos si la canción terminó para mostrar la pantalla de resultados
            if (conductor != null && conductor.GetComponent<AudioSource>() != null)
            {
                AudioSource audio = conductor.GetComponent<AudioSource>();
                
                // Si estaba sonando y de repente ya no (y no estamos en pausa), el nivel terminó
                if (audio.time > 0 && !audio.isPlaying && uiManager.IsHUDActive())
                {
                    EndLevel();
                }
            }
        }

        public void EndLevel()
        {
            Debug.Log("[GameManager] Nivel Terminado.");
            conductor.StopSong();
            uiManager.ShowResults();
        }
    }
}