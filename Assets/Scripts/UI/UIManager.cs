using UnityEngine;
using UnityEngine.UI;
using TMPro; 
using RhythmHealth.Data;
using RhythmHealth.Core;

namespace RhythmHealth.UI
{
    /// <summary>
    /// Controla qué pantalla está viendo el jugador (Paneles de Canvas).
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [Header("Paneles Principales")]
        public GameObject panelMainMenu;
        public GameObject panelLevelSelect;
        public GameObject panelHUD;
        public GameObject panelResults;

        [Header("Selector de Niveles")]
        public Transform levelListContainer; 
        public GameObject levelButtonPrefab; 

        private GameManager gameManager;

        public void Initialize(GameManager gm, BeatmapData[] levels)
        {
            gameManager = gm;
            PopulateLevelSelect(levels);
        }

        private void HideAll()
        {
            panelMainMenu.SetActive(false);
            panelLevelSelect.SetActive(false);
            panelHUD.SetActive(false);
            panelResults.SetActive(false);
        }

        public void ShowMainMenu() { HideAll(); panelMainMenu.SetActive(true); }
        public void ShowLevelSelect() { HideAll(); panelLevelSelect.SetActive(true); }
        public void ShowHUD() { HideAll(); panelHUD.SetActive(true); }
        public void ShowResults() { HideAll(); panelResults.SetActive(true); }

        public bool IsHUDActive() { return panelHUD.activeSelf; }

        // --- Eventos de Botones ---
        public void OnClickPlayButton() { ShowLevelSelect(); }
        public void OnClickReturnToMenu() { ShowMainMenu(); }

        // --- Generación Dinámica ---
        private void PopulateLevelSelect(BeatmapData[] levels)
        {
            if (levelListContainer == null)
            {
                Debug.LogError("<b>[UIManager]</b> ¡Falta asignar el 'Level List Container' en el Inspector!");
                return;
            }

            if (levelButtonPrefab == null)
            {
                Debug.LogError("<b>[UIManager]</b> ¡Falta asignar el 'Level Button Prefab' en el Inspector!");
                return;
            }

            // Limpiamos botones viejos (por si recargamos)
            foreach (Transform child in levelListContainer) 
            {
                Destroy(child.gameObject);
            }

            if (levels == null || levels.Length == 0) return;

            // Creamos el botón complejo por cada nivel
            foreach (BeatmapData level in levels)
            {
                GameObject btnObj = Instantiate(levelButtonPrefab, levelListContainer);
                
                // Buscamos el Texto (TMP) dentro de toda la estructura
                TMP_Text btnText = btnObj.GetComponentInChildren<TMP_Text>();
                if (btnText != null)
                {
                    btnText.text = $"{level.songTitle}\n<size=70%>{level.bpm} BPM</size>";
                }

                // SOLUCIÓN: Usamos GetComponentInChildren para buscar el Botón ("Claim/Play")
                // sin importar qué tan profundo esté escondido en el diseño del Prefab.
                Button btn = btnObj.GetComponentInChildren<Button>();
                if (btn != null)
                {
                    btn.onClick.AddListener(() => {
                        gameManager.StartLevel(level);
                    });
                }
                else
                {
                    Debug.LogWarning($"[UIManager] No se encontró ningún componente Button dentro del prefab {levelButtonPrefab.name}.");
                }
            }
        }
    }
}