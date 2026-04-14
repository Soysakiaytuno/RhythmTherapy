using UnityEngine;
using UnityEditor;
using RhythmHealth.Data;

namespace RhythmHealth.EditorTools
{
    public class BeatmapEditorWindow : EditorWindow
    {
        private BeatmapData currentBeatmap;
        private SerializedObject serializedBeatmap;
        private SerializedProperty eventsProperty;
        private Vector2 scrollPos;

        private AudioClip metronomeTickClip;

        private bool isPlaying = false;
        private bool useMetronome = true;
        private AudioSource previewSource;
        private AudioSource tickSource;
        
        private double dspStartTime;
        private double nextTickTime;
        private int nextBeatToTick = 0;

        // Variables dinámicas para soportar cambios en tiempo real durante la preview
        private float currentActiveBPM;
        private double lastBpmChangeTime;
        private float accumulatedBeats;

        [MenuItem("Window/Rhythm Health/Beatmap Editor")]
        public static void ShowWindow()
        {
            BeatmapEditorWindow window = GetWindow<BeatmapEditorWindow>("Beatmap Editor");
            window.minSize = new Vector2(450, 650);
            window.Show();
        }

        private void OnEnable()
        {
            if (currentBeatmap != null)
            {
                serializedBeatmap = new SerializedObject(currentBeatmap);
                eventsProperty = serializedBeatmap.FindProperty("events");
            }
        }

        private void OnGUI()
        {
            GUILayout.Label("Configuración de Nivel Rítmico", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            EditorGUI.BeginChangeCheck();
            BeatmapData newBeatmap = (BeatmapData)EditorGUILayout.ObjectField("Nivel a Editar (Beatmap)", currentBeatmap, typeof(BeatmapData), false);
            
            if (EditorGUI.EndChangeCheck())
            {
                if (isPlaying) StopPreview(); 
                
                currentBeatmap = newBeatmap;
                if (currentBeatmap != null)
                {
                    serializedBeatmap = new SerializedObject(currentBeatmap);
                    eventsProperty = serializedBeatmap.FindProperty("events");
                }
            }

            if (currentBeatmap == null)
            {
                EditorGUILayout.HelpBox("Crea o arrastra un archivo BeatmapData para comenzar a editar.", MessageType.Info);
                return;
            }

            EditorGUILayout.Space();
            DrawBeatmapSettings();
            
            EditorGUILayout.Space();
            DrawPlaybackControls();
            
            EditorGUILayout.Space();
            DrawEventsList();
        }

        private void DrawBeatmapSettings()
        {
            GUILayout.Label("Ajustes Iniciales de Canción", EditorStyles.boldLabel);
            
            Undo.RecordObject(currentBeatmap, "Modificar Beatmap");

            currentBeatmap.musicClip = (AudioClip)EditorGUILayout.ObjectField("Archivo de Audio", currentBeatmap.musicClip, typeof(AudioClip), false);
            currentBeatmap.bpm = EditorGUILayout.FloatField("BPM Inicial", currentBeatmap.bpm);
            currentBeatmap.firstBeatOffset = EditorGUILayout.FloatField("Offset de Inicio (ms)", currentBeatmap.firstBeatOffset);

            if (GUI.changed) EditorUtility.SetDirty(currentBeatmap);
        }

        private void DrawPlaybackControls()
        {
            GUILayout.Label("Previsualización y Metrónomo", EditorStyles.boldLabel);
            
            metronomeTickClip = (AudioClip)EditorGUILayout.ObjectField("Sonido Metrónomo (Opcional)", metronomeTickClip, typeof(AudioClip), false);
            useMetronome = EditorGUILayout.Toggle("Activar Metrónomo", useMetronome);

            EditorGUILayout.Space();

            GUILayout.BeginHorizontal();
            GUI.enabled = !isPlaying && currentBeatmap.musicClip != null; 
            if (GUILayout.Button("▶ Reproducir (Test)", GUILayout.Height(30))) StartPreview();

            GUI.enabled = isPlaying; 
            if (GUILayout.Button("⏹ Detener", GUILayout.Height(30))) StopPreview();
            GUI.enabled = true; 
            GUILayout.EndHorizontal();

            EditorGUILayout.Space();

            float currentBeat = 0f;
            if (isPlaying && previewSource != null)
            {
                currentBeat = CalculateCurrentBeat(AudioSettings.dspTime);
                Repaint(); 
            }
            
            DrawTimeline(currentBeat);
            
            if (isPlaying)
            {
                GUILayout.Label($"Beat Actual: {Mathf.Max(0, currentBeat):F2} | BPM Actual: {currentActiveBPM}", EditorStyles.boldLabel);
            }
        }

        private float CalculateCurrentBeat(double dspTime)
        {
            // Lógica simplificada de beats acumulados para soportar el "Timeline"
            // Nota: En un nivel avanzado, esta función iterará sobre la lista de eventos ChangeBPM
            // para saber exactamente en qué BPM estamos. Por ahora, calcula linealmente sobre el BPM Inicial
            // para mantener estable la línea visual del editor.
            float offsetSeconds = currentBeatmap.firstBeatOffset / 1000f;
            float secPerBeat = 60f / currentActiveBPM;
            float songPosition = (float)(dspTime - lastBpmChangeTime);
            if (songPosition < 0) songPosition = 0; 
            
            return accumulatedBeats + (songPosition / secPerBeat);
        }

        private void DrawTimeline(float currentBeat)
        {
            if (currentBeatmap == null || currentBeatmap.musicClip == null || currentBeatmap.bpm <= 0) return;

            float offsetSeconds = currentBeatmap.firstBeatOffset / 1000f;
            float secPerBeat = 60f / currentBeatmap.bpm;
            float totalBeats = (currentBeatmap.musicClip.length - offsetSeconds) / secPerBeat;
            
            Rect rect = GUILayoutUtility.GetRect(GUIContent.none, EditorStyles.label, GUILayout.Height(30), GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, new Color(0.15f, 0.15f, 0.15f)); 

            if (currentBeatmap.events != null)
            {
                foreach (var ev in currentBeatmap.events)
                {
                    float normalizedPos = ev.targetBeat / totalBeats;
                    if (normalizedPos >= 0 && normalizedPos <= 1f)
                    {
                        Rect evRect = new Rect(rect.x + (normalizedPos * rect.width) - 2f, rect.y + 5, 4f, 20f);
                        
                        Color evColor = Color.white;
                        switch (ev.type)
                        {
                            case BeatmapEventType.LoadMinigame: evColor = Color.cyan; break;
                            case BeatmapEventType.ActionCue: evColor = Color.green; break;
                            case BeatmapEventType.CustomCommand: evColor = Color.yellow; break;
                            case BeatmapEventType.ChangeBPM: evColor = Color.magenta; break; // MAGENTA PARA BPM
                            case BeatmapEventType.ChangeVolume: evColor = new Color(1f, 0.5f, 0f); break; // NARANJA PARA VOLUMEN
                        }
                        
                        EditorGUI.DrawRect(evRect, evColor);
                    }
                }
            }

            if (isPlaying)
            {
                float playheadPos = currentBeat / totalBeats;
                if (playheadPos >= 0 && playheadPos <= 1f)
                {
                    Rect playheadRect = new Rect(rect.x + (playheadPos * rect.width) - 1f, rect.y, 2f, 30f);
                    EditorGUI.DrawRect(playheadRect, Color.red);
                }
            }
        }

        private void DrawEventsList()
        {
            if (serializedBeatmap == null || eventsProperty == null) return;

            EditorGUILayout.Space();
            GUILayout.Label("Coreografía (Lista de Eventos)", EditorStyles.boldLabel);
            
            GUILayout.BeginHorizontal();
            GUILayout.Label("<color=#00FFFF>■ Minijuego</color>", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.Label("<color=#00FF00>■ Pose (Cue)</color>", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.Label("<color=#FFFF00>■ Comando</color>", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.EndHorizontal();
            
            GUILayout.BeginHorizontal();
            GUILayout.Label("<color=#FF00FF>■ Cambio BPM</color>", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.Label("<color=#FF8000>■ Cambio Volumen</color>", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.EndHorizontal();

            EditorGUILayout.Space();

            serializedBeatmap.Update();
            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);
            EditorGUILayout.PropertyField(eventsProperty, new GUIContent("Eventos Musicales"), true);
            EditorGUILayout.EndScrollView();
            serializedBeatmap.ApplyModifiedProperties();
        }

        private void StartPreview()
        {
            if (currentBeatmap == null || currentBeatmap.musicClip == null) return;

            if (previewSource == null)
            {
                GameObject go = new GameObject("[BeatmapEditor_AudioPreview]");
                go.hideFlags = HideFlags.HideAndDontSave; 
                previewSource = go.AddComponent<AudioSource>();
                tickSource = go.AddComponent<AudioSource>();
            }

            previewSource.clip = currentBeatmap.musicClip;
            previewSource.volume = 1f; // Resetea el volumen al iniciar
            tickSource.clip = metronomeTickClip;
            
            double startDelay = 0.25;
            dspStartTime = AudioSettings.dspTime + startDelay;
            
            // Inicializar las variables dinámicas
            currentActiveBPM = currentBeatmap.bpm;
            lastBpmChangeTime = dspStartTime + (currentBeatmap.firstBeatOffset / 1000f);
            accumulatedBeats = 0f;

            previewSource.PlayScheduled(dspStartTime);
            
            isPlaying = true;
            nextBeatToTick = 0;

            float offsetSeconds = currentBeatmap.firstBeatOffset / 1000f;
            float secPerBeat = 60f / currentActiveBPM;

            while (offsetSeconds + (nextBeatToTick * secPerBeat) < 0) nextBeatToTick++;

            nextTickTime = dspStartTime + offsetSeconds + (nextBeatToTick * secPerBeat);

            EditorApplication.update += EditorUpdateLogic;
        }

        private void StopPreview()
        {
            isPlaying = false;
            EditorApplication.update -= EditorUpdateLogic;

            if (previewSource != null)
            {
                DestroyImmediate(previewSource.gameObject);
                previewSource = null;
                tickSource = null;
            }
        }

        private void EditorUpdateLogic()
        {
            if (!isPlaying || previewSource == null)
            {
                StopPreview();
                return;
            }

            double currentDspTime = AudioSettings.dspTime;

            if (currentDspTime > dspStartTime + 0.1 && !previewSource.isPlaying)
            {
                StopPreview();
                return;
            }

            // --- PROCESAR EVENTOS DE EDITOR EN TIEMPO REAL ---
            float currentBeat = CalculateCurrentBeat(currentDspTime);
            ProcessRealtimeEditorEvents(currentBeat);

            float secPerBeat = 60f / currentActiveBPM;

            while (useMetronome && nextTickTime < currentDspTime + 0.1)
            {
                if (tickSource != null && tickSource.clip != null) tickSource.PlayScheduled(nextTickTime);
                else if (tickSource == null && currentDspTime >= nextTickTime) EditorApplication.Beep(); 

                nextBeatToTick++;
                // Recalculamos el próximo tick basados en el ancla del último cambio de BPM
                nextTickTime = lastBpmChangeTime + ((nextBeatToTick - accumulatedBeats) * secPerBeat);
            }
        }

        // Evalúa si en este frame hemos cruzado algún evento de Cambio de BPM o Volumen
        private void ProcessRealtimeEditorEvents(float currentBeat)
        {
            if (currentBeatmap.events == null) return;

            foreach (var ev in currentBeatmap.events)
            {
                // Si el cabezal de reproducción cruza el TargetBeat (+/- un margen diminuto)
                if (currentBeat >= ev.targetBeat && currentBeat < ev.targetBeat + 0.1f)
                {
                    if (ev.type == BeatmapEventType.ChangeVolume)
                    {
                        previewSource.volume = ev.systemTargetValue; // Cambiamos el volumen al vuelo
                    }
                    else if (ev.type == BeatmapEventType.ChangeBPM && ev.systemTargetValue != currentActiveBPM && ev.systemTargetValue > 0)
                    {
                        // Lógica matemática para cambiar el BPM sin romper la línea de tiempo
                        accumulatedBeats = ev.targetBeat;
                        lastBpmChangeTime = AudioSettings.dspTime;
                        currentActiveBPM = ev.systemTargetValue;
                    }
                }
            }
        }

        private void OnDestroy()
        {
            StopPreview(); 
        }
    }
}