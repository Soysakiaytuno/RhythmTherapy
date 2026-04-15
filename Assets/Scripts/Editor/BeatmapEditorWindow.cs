using UnityEngine;
using UnityEditor;
using RhythmHealth.Data;
using System.Collections.Generic;

namespace RhythmHealth.EditorTools
{
    public class BeatmapEditorWindow : EditorWindow
    {
        private BeatmapData currentBeatmap;
        private SerializedObject serializedBeatmap;
        private SerializedProperty eventsProperty;
        
        // Variables de UI generales
        private Vector2 mainScrollPos;
        private AudioClip metronomeTickClip;

        // Variables de Estado de Reproducción
        private bool isPlaying = false;
        private bool useMetronome = true;
        private AudioSource previewSource;
        private AudioSource tickSource;
        
        private double dspStartTime;
        private double nextTickTime;
        private int nextBeatToTick = 0;
        private float currentActiveBPM;
        private double lastBpmChangeTime;
        private float accumulatedBeats;

        // --- VARIABLES DE LA LÍNEA DE TIEMPO (UX) ---
        private Vector2 timelineScrollPos;
        private float timelineZoom = 1f;
        private int draggingEventIndex = -1;
        private int resizingEventIndex = -1; // NUEVO: Para estirar bloques
        
        // Opciones de Snap
        private readonly string[] snapOptions = { "Libre", "1/1 (Beat Entero)", "1/2 (Medio)", "1/3 (Tercillo)", "1/4 (Cuarto)", "1/8 (Octavo)" };
        private readonly float[] snapValues = { 0f, 1f, 0.5f, 1f/3f, 0.25f, 0.125f };
        private int selectedSnapIndex = 4; // Por defecto a 1/4 de compás
        // ---------------------------------------------------

        [MenuItem("Window/Rhythm Health/Beatmap Editor")]
        public static void ShowWindow()
        {
            BeatmapEditorWindow window = GetWindow<BeatmapEditorWindow>("Beatmap Editor");
            window.minSize = new Vector2(500, 700);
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
            mainScrollPos = EditorGUILayout.BeginScrollView(mainScrollPos);

            GUILayout.Label("Configuración de Nivel Rítmico", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            EditorGUI.BeginChangeCheck();
            BeatmapData newBeatmap = (BeatmapData)EditorGUILayout.ObjectField("Nivel a Editar", currentBeatmap, typeof(BeatmapData), false);
            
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
                EditorGUILayout.EndScrollView();
                return;
            }

            EditorGUILayout.Space();
            DrawBeatmapSettings();
            
            EditorGUILayout.Space();
            DrawPlaybackControls();
            
            EditorGUILayout.Space();
            DrawTimelineUX(); 
            
            EditorGUILayout.Space();
            DrawCustomEventsList(); // NUEVO INSPECTOR CONDICIONAL

            EditorGUILayout.EndScrollView();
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
            GUILayout.Label("Controles Principales", EditorStyles.boldLabel);
            
            metronomeTickClip = (AudioClip)EditorGUILayout.ObjectField("Sonido Metrónomo", metronomeTickClip, typeof(AudioClip), false);
            useMetronome = EditorGUILayout.Toggle("Activar Metrónomo", useMetronome);

            GUILayout.BeginHorizontal();
            GUI.enabled = !isPlaying && currentBeatmap.musicClip != null; 
            if (GUILayout.Button("▶ Reproducir (Test)", GUILayout.Height(30))) StartPreview();
            GUI.enabled = isPlaying; 
            if (GUILayout.Button("⏹ Detener", GUILayout.Height(30))) StopPreview();
            GUI.enabled = true; 
            GUILayout.EndHorizontal();
        }

        private void DrawTimelineUX()
        {
            if (currentBeatmap.musicClip == null || currentBeatmap.bpm <= 0) return;

            EditorGUILayout.Space();
            
            GUILayout.BeginHorizontal();
            GUILayout.Label("Línea de Tiempo Interactiva", EditorStyles.boldLabel);
            selectedSnapIndex = EditorGUILayout.Popup("Snap (Rejilla):", selectedSnapIndex, snapOptions, GUILayout.Width(250));
            GUILayout.EndHorizontal();
            
            EditorGUILayout.HelpBox("CONTROLES: [CTRL + Rueda Ratón] = Zoom | [Arrastrar Cajas] = Mover | [Arrastrar Borde Derecho] = Estirar", MessageType.Info);

            float offsetSeconds = currentBeatmap.firstBeatOffset / 1000f;
            float secPerBeat = 60f / currentBeatmap.bpm;
            float totalBeats = (currentBeatmap.musicClip.length - offsetSeconds) / secPerBeat;
            
            Rect viewRect = EditorGUILayout.GetControlRect(false, 120f, GUILayout.ExpandWidth(true));
            
            Event e = Event.current;
            if (viewRect.Contains(e.mousePosition) && e.type == EventType.ScrollWheel && e.control)
            {
                timelineZoom -= e.delta.y * 0.05f;
                timelineZoom = Mathf.Clamp(timelineZoom, 0.5f, 20f); 
                e.Use();
            }

            float visibleBeatsAtZoom1 = 20f;
            float basePixelsPerBeat = viewRect.width / visibleBeatsAtZoom1;
            
            float contentWidth = Mathf.Max(viewRect.width, basePixelsPerBeat * totalBeats * timelineZoom);
            Rect contentRect = new Rect(0, 0, contentWidth, viewRect.height - 20f);

            timelineScrollPos = GUI.BeginScrollView(viewRect, timelineScrollPos, contentRect);

            EditorGUI.DrawRect(new Rect(0, 0, contentWidth, contentRect.height), new Color(0.12f, 0.12f, 0.12f));

            // Regla de Beats
            float pixelsPerBeat = contentWidth / totalBeats;
            for (int i = 0; i <= totalBeats; i++)
            {
                float xPos = i * pixelsPerBeat;
                EditorGUI.DrawRect(new Rect(xPos, 0, 1, contentRect.height), new Color(1f, 1f, 1f, 0.25f));
                GUI.Label(new Rect(xPos + 3, 2, 40, 15), i.ToString(), EditorStyles.miniLabel);
                
                if (i < totalBeats)
                {
                    if (pixelsPerBeat > 25f) EditorGUI.DrawRect(new Rect(xPos + (pixelsPerBeat/2), 15, 1, contentRect.height - 15), new Color(1f, 1f, 1f, 0.1f));
                    if (pixelsPerBeat > 60f) 
                    {
                        EditorGUI.DrawRect(new Rect(xPos + (pixelsPerBeat * 0.25f), 25, 1, contentRect.height - 25), new Color(1f, 1f, 1f, 0.05f));
                        EditorGUI.DrawRect(new Rect(xPos + (pixelsPerBeat * 0.75f), 25, 1, contentRect.height - 25), new Color(1f, 1f, 1f, 0.05f));
                    }
                }
            }

            // DIBUJAR EVENTOS
            List<Rect> drawnRects = new List<Rect>();
            
            if (currentBeatmap.events != null)
            {
                for (int i = 0; i < currentBeatmap.events.Count; i++)
                {
                    var ev = currentBeatmap.events[i];
                    float normalizedPos = ev.targetBeat / totalBeats;
                    
                    if (normalizedPos >= 0 && normalizedPos <= 1f)
                    {
                        // 1. FORZAR TAMAÑOS (Los bloques fijos miden exactamente 0.5 beats)
                        bool isFixedSize = (ev.type == BeatmapEventType.LoadMinigame || ev.type == BeatmapEventType.ChangeBPM || ev.type == BeatmapEventType.ChangeVolume);
                        float eventLengthInBeats = isFixedSize ? 0.5f : ev.lengthInBeats;
                        
                        if (isFixedSize) {
                            ev.lengthInBeats = 0.5f; // Forzar en datos
                            ev.isStretchable = false;
                        }

                        // 2. CALCULAR ANCHO DINÁMICO
                        float ex = normalizedPos * contentWidth;
                        float boxWidth = (eventLengthInBeats / totalBeats) * contentWidth;
                        boxWidth = Mathf.Max(boxWidth, 10f); // Mínimo de 10px para que se pueda clickear
                        float boxHeight = 20f;
                        float ey = contentRect.height - boxHeight - 5f; 
                        
                        Rect evRect = new Rect(ex, ey, boxWidth, boxHeight);

                        // ALGORITMO STACKING
                        bool overlaps = true;
                        int safetyGuard = 0;
                        while (overlaps && safetyGuard < 10)
                        {
                            overlaps = false;
                            foreach (var dr in drawnRects)
                            {
                                if (dr.Overlaps(evRect))
                                {
                                    evRect.y -= (boxHeight + 2f); 
                                    overlaps = true;
                                    break;
                                }
                            }
                            safetyGuard++;
                        }
                        
                        drawnRects.Add(evRect);

                        Color evColor = Color.white;
                        switch (ev.type)
                        {
                            case BeatmapEventType.LoadMinigame: evColor = Color.cyan; break;
                            case BeatmapEventType.ActionCue: evColor = Color.green; break;
                            case BeatmapEventType.CustomCommand: evColor = Color.yellow; break;
                            case BeatmapEventType.ChangeBPM: evColor = Color.magenta; break;
                            case BeatmapEventType.ChangeVolume: evColor = new Color(1f, 0.5f, 0f); break;
                        }

                        if (draggingEventIndex == i || resizingEventIndex == i) evColor = Color.white; 

                        // Dibujar Caja
                        EditorGUI.DrawRect(evRect, evColor);
                        
                        // Dibujar "Handle" de estiramiento en el borde derecho
                        if (ev.isStretchable)
                        {
                            Rect handleRect = new Rect(evRect.xMax - 5f, evRect.y, 5f, evRect.height);
                            EditorGUI.DrawRect(handleRect, new Color(1f, 1f, 1f, 0.5f));
                            EditorGUIUtility.AddCursorRect(handleRect, MouseCursor.ResizeHorizontal);
                        }
                    }
                    else
                    {
                        drawnRects.Add(new Rect(-100, -100, 0, 0)); 
                    }
                }
            }

            // LÓGICA DE RATÓN (DRAG Y RESIZE)
            int controlID = GUIUtility.GetControlID(FocusType.Passive);
            switch (e.type)
            {
                case EventType.MouseDown:
                    if (e.button == 0 && contentRect.Contains(e.mousePosition))
                    {
                        for (int i = drawnRects.Count - 1; i >= 0; i--)
                        {
                            // 1ro: Chequear si clickeamos el borde derecho (Resize)
                            var ev = currentBeatmap.events[i];
                            if (ev.isStretchable)
                            {
                                // Hacemos el área de clic de resize un poco más grande (10px) para facilitar agarrarlo
                                Rect clickHandle = new Rect(drawnRects[i].xMax - 10f, drawnRects[i].y, 10f, 20f);
                                if (clickHandle.Contains(e.mousePosition))
                                {
                                    resizingEventIndex = i;
                                    GUIUtility.hotControl = controlID;
                                    e.Use();
                                    break;
                                }
                            }

                            // 2do: Si no fue resize, chequear si clickeamos el cuerpo (Drag)
                            if (drawnRects[i].Contains(e.mousePosition))
                            {
                                draggingEventIndex = i;
                                GUIUtility.hotControl = controlID;
                                e.Use();
                                break;
                            }
                        }
                    }
                    break;
                    
                case EventType.MouseDrag:
                    // LOGICA DE ESTIRAMIENTO (RESIZE)
                    if (GUIUtility.hotControl == controlID && resizingEventIndex != -1)
                    {
                        Undo.RecordObject(currentBeatmap, "Resize Event");
                        
                        var ev = currentBeatmap.events[resizingEventIndex];
                        float rightEdgeBeat = (e.mousePosition.x / contentWidth) * totalBeats;
                        
                        float snapVal = snapValues[selectedSnapIndex];
                        if (snapVal > 0f) rightEdgeBeat = Mathf.Round(rightEdgeBeat / snapVal) * snapVal;
                        
                        float newLength = rightEdgeBeat - ev.targetBeat;
                        // Mínimo de longitud es el snap actual o 0.1 si estamos libres
                        ev.lengthInBeats = Mathf.Max(snapVal > 0f ? snapVal : 0.1f, newLength); 
                        
                        EditorUtility.SetDirty(currentBeatmap);
                        Repaint();
                        e.Use();
                    }
                    // LOGICA DE MOVER (DRAG)
                    else if (GUIUtility.hotControl == controlID && draggingEventIndex != -1)
                    {
                        Undo.RecordObject(currentBeatmap, "Mover Evento");
                        
                        float newBeat = (e.mousePosition.x / contentWidth) * totalBeats;
                        
                        float snapVal = snapValues[selectedSnapIndex];
                        if (snapVal > 0f) newBeat = Mathf.Round(newBeat / snapVal) * snapVal;
                        
                        currentBeatmap.events[draggingEventIndex].targetBeat = Mathf.Max(0, newBeat);
                        EditorUtility.SetDirty(currentBeatmap);
                        
                        Repaint();
                        e.Use();
                    }
                    break;
                    
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == controlID)
                    {
                        draggingEventIndex = -1;
                        resizingEventIndex = -1;
                        GUIUtility.hotControl = 0;
                        
                        currentBeatmap.events.Sort((a, b) => a.targetBeat.CompareTo(b.targetBeat));
                        EditorUtility.SetDirty(currentBeatmap);
                        
                        Repaint();
                        e.Use();
                    }
                    break;
            }

            if (isPlaying)
            {
                float currentBeat = CalculateCurrentBeat(AudioSettings.dspTime);
                float playheadPos = currentBeat / totalBeats;
                
                if (playheadPos >= 0 && playheadPos <= 1f)
                {
                    float hx = playheadPos * contentWidth;
                    EditorGUI.DrawRect(new Rect(hx, 0, 2f, contentRect.height), Color.red);
                }
                
                GUILayout.Label($"Beat Actual: {Mathf.Max(0, currentBeat):F2} | BPM Actual: {currentActiveBPM}", EditorStyles.boldLabel);
                Repaint(); 
            }

            GUI.EndScrollView();
        }

        // =====================================================================
        // MAGIA UX: INSPECTOR CONDICIONAL
        // =====================================================================
        private void DrawCustomEventsList()
        {
            if (serializedBeatmap == null || eventsProperty == null) return;

            EditorGUILayout.Space();
            GUILayout.Label("Coreografía (Lista de Configuración)", EditorStyles.boldLabel);
            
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

            // Botón Gigante de Añadir Evento
            if (GUILayout.Button("➕ Añadir Nuevo Evento", GUILayout.Height(30)))
            {
                eventsProperty.arraySize++;
                var newEv = eventsProperty.GetArrayElementAtIndex(eventsProperty.arraySize - 1);
                newEv.FindPropertyRelative("targetBeat").floatValue = 0f;
                newEv.FindPropertyRelative("lengthInBeats").floatValue = 0.5f;
                newEv.FindPropertyRelative("isStretchable").boolValue = false;
                
                // Ordenar automáticamente
                serializedBeatmap.ApplyModifiedProperties();
                currentBeatmap.events.Sort((a, b) => a.targetBeat.CompareTo(b.targetBeat));
                serializedBeatmap.Update();
            }

            EditorGUILayout.Space();

            // DIBUJO CONDICIONAL DEL INSPECTOR
            for (int i = 0; i < eventsProperty.arraySize; i++)
            {
                SerializedProperty evProp = eventsProperty.GetArrayElementAtIndex(i);
                SerializedProperty targetBeatProp = evProp.FindPropertyRelative("targetBeat");
                SerializedProperty typeProp = evProp.FindPropertyRelative("type");

                string evName = typeProp.enumDisplayNames[typeProp.enumValueIndex];
                
                // Diseño de "Caja" o Foldout personalizado
                Rect rect = EditorGUILayout.GetControlRect();
                evProp.isExpanded = EditorGUI.Foldout(new Rect(rect.x, rect.y, rect.width - 60, rect.height), evProp.isExpanded, $"[{targetBeatProp.floatValue:F2}] {evName}", true);
                
                // Botón rojo de Borrar junto al nombre
                GUI.backgroundColor = new Color(0.9f, 0.3f, 0.3f);
                if (GUI.Button(new Rect(rect.xMax - 55, rect.y, 55, rect.height), "Borrar"))
                {
                    eventsProperty.DeleteArrayElementAtIndex(i);
                    i--; // Evitar salto de índice
                    GUI.backgroundColor = Color.white;
                    continue;
                }
                GUI.backgroundColor = Color.white;

                // Solo si lo desplegamos (Flecha abajo), mostramos variables condicionales
                if (evProp.isExpanded)
                {
                    EditorGUI.indentLevel++;
                    
                    EditorGUILayout.PropertyField(targetBeatProp, new GUIContent("Start Beat"));
                    EditorGUILayout.PropertyField(typeProp, new GUIContent("Tipo de Evento"));
                    
                    BeatmapEventType evType = (BeatmapEventType)typeProp.enumValueIndex;
                    
                    EditorGUILayout.Space(5);
                    
                    // --- REGLAS CONDICIONALES DE UX ---
                    
                    if (evType == BeatmapEventType.LoadMinigame) 
                    {
                        EditorGUILayout.PropertyField(evProp.FindPropertyRelative("minigamePrefab"), new GUIContent("Prefab 3D/2D"));
                        EditorGUILayout.PropertyField(evProp.FindPropertyRelative("preWarningBeats"), new GUIContent("Beats de Pre-carga"));
                    }
                    else if (evType == BeatmapEventType.ActionCue) 
                    {
                        EditorGUILayout.PropertyField(evProp.FindPropertyRelative("expectedPose"), new GUIContent("Pose Esperada"));
                        EditorGUILayout.PropertyField(evProp.FindPropertyRelative("tolerance"), new GUIContent("Margen Error (+/- Beats)"));
                        EditorGUILayout.PropertyField(evProp.FindPropertyRelative("preWarningBeats"), new GUIContent("Aviso Previo (Beats)"));
                        
                        EditorGUILayout.PropertyField(evProp.FindPropertyRelative("isStretchable"), new GUIContent("¿Permitir Estirar?"));
                        if (evProp.FindPropertyRelative("isStretchable").boolValue)
                        {
                            EditorGUILayout.PropertyField(evProp.FindPropertyRelative("lengthInBeats"), new GUIContent("Duración de la Pose (Beats)"));
                        }
                    }
                    else if (evType == BeatmapEventType.CustomCommand) 
                    {
                        EditorGUILayout.PropertyField(evProp.FindPropertyRelative("commandID"), new GUIContent("ID del Comando"));
                        EditorGUILayout.PropertyField(evProp.FindPropertyRelative("parameters"), new GUIContent("Parámetros Extras"));
                        
                        EditorGUILayout.PropertyField(evProp.FindPropertyRelative("isStretchable"), new GUIContent("¿Permitir Estirar?"));
                        if (evProp.FindPropertyRelative("isStretchable").boolValue)
                        {
                            EditorGUILayout.PropertyField(evProp.FindPropertyRelative("lengthInBeats"), new GUIContent("Duración del Comando"));
                        }
                    }
                    else if (evType == BeatmapEventType.ChangeBPM || evType == BeatmapEventType.ChangeVolume) 
                    {
                        string labelStr = (evType == BeatmapEventType.ChangeBPM) ? "Nuevo BPM (Ej: 140)" : "Nuevo Volumen (0 a 1)";
                        EditorGUILayout.PropertyField(evProp.FindPropertyRelative("systemTargetValue"), new GUIContent(labelStr));
                        EditorGUILayout.HelpBox("Este bloque tiene duración visual fija de 0.5", MessageType.None);
                    }

                    EditorGUILayout.Space(10);
                    EditorGUI.indentLevel--;
                }
            }

            serializedBeatmap.ApplyModifiedProperties();
        }

        private float CalculateCurrentBeat(double dspTime)
        {
            float offsetSeconds = currentBeatmap.firstBeatOffset / 1000f;
            float secPerBeat = 60f / currentActiveBPM;
            float songPosition = (float)(dspTime - lastBpmChangeTime);
            if (songPosition < 0) songPosition = 0; 
            return accumulatedBeats + (songPosition / secPerBeat);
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
            previewSource.volume = 1f; 
            tickSource.clip = metronomeTickClip;
            double startDelay = 0.25;
            dspStartTime = AudioSettings.dspTime + startDelay;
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
            float currentBeat = CalculateCurrentBeat(currentDspTime);
            ProcessRealtimeEditorEvents(currentBeat);
            float secPerBeat = 60f / currentActiveBPM;
            while (useMetronome && nextTickTime < currentDspTime + 0.1)
            {
                if (tickSource != null && tickSource.clip != null) tickSource.PlayScheduled(nextTickTime);
                else if (tickSource == null && currentDspTime >= nextTickTime) EditorApplication.Beep(); 
                nextBeatToTick++;
                nextTickTime = lastBpmChangeTime + ((nextBeatToTick - accumulatedBeats) * secPerBeat);
            }
        }

        private void ProcessRealtimeEditorEvents(float currentBeat)
        {
            if (currentBeatmap.events == null) return;
            foreach (var ev in currentBeatmap.events)
            {
                if (currentBeat >= ev.targetBeat && currentBeat < ev.targetBeat + 0.1f)
                {
                    if (ev.type == BeatmapEventType.ChangeVolume) previewSource.volume = ev.systemTargetValue; 
                    else if (ev.type == BeatmapEventType.ChangeBPM && ev.systemTargetValue != currentActiveBPM && ev.systemTargetValue > 0)
                    {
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