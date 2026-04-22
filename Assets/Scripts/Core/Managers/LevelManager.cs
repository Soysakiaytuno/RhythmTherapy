using UnityEngine;
using RhythmHealth.Data;

namespace RhythmHealth.Core
{
    /// <summary>
    /// Se encarga exclusivamente de buscar, cargar y administrar los niveles disponibles.
    /// </summary>
    public class LevelManager : MonoBehaviour
    {
        private BeatmapData[] availableLevels;

        public void LoadLevels()
        {
            // Carga todos los archivos BeatmapData que estén dentro de cualquier carpeta llamada "Resources/Levels"
            availableLevels = Resources.LoadAll<BeatmapData>("Levels");
            
            if (availableLevels.Length == 0)
            {
                Debug.LogWarning("[LevelManager] No se encontraron niveles. ¿Creaste la carpeta Resources/Levels?");
            }
            else
            {
                Debug.Log($"[LevelManager] Se cargaron {availableLevels.Length} niveles exitosamente.");
            }
        }

        public BeatmapData[] GetLevels()
        {
            return availableLevels;
        }
    }
}