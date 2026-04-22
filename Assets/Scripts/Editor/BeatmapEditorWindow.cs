using UnityEngine;
using UnityEditor;
using RhythmHealth.Data;
using RhythmHealth.Minigames;
using System.Collections.Generic;
using System.Linq;
using RhythmHealth.Core.Input;

namespace RhythmHealth.EditorTools
{
    public class BeatmapEditorWindow : EditorWindow
    {
        private BeatmapData currentBeatmap;
        private SerializedObject serializedBeatmap;
        private SerializedProperty eventsProperty;
        
        private Vector2 mainScrollPos;
        private AudioClip metronomeTickClip;

        private bool isPlaying = false;
        private bool isPaused = false;
        private bool useMetronome = true;
        private bool autoplayMode = true; 

        private AudioSource previewSource;
        private AudioSource tickSource;
        
        private float playheadBeat = 0f;
        private float lastStartedBeat = 0f;
        
        private double dspStartTime;
        private int nextBeatToTick = 0;
        private float currentActiveBPM;
        private float accumulatedBeats;

        private Vector2 timelineScrollPos;
        private float timelineZoom = 1f;
        private int draggingEventIndex = -1;
        private int resizingEventIndex = -1; 
        
        // --- NUEVAS VARIABLES DE UI (SELECCIÓN Y FILTROS) ---
        private List<int> selectedEvents = new List<int>();
        private bool isDragSelecting = false;
        private Vector2 dragSelectStartPos;
        private Rect dragSelectRect;
        private int isolatedEventIndex = -1; // -1 significa que no hay filtro
        
        private readonly string[] snapOptions = { "Libre", "1/1 (Beat Entero)", "1/2 (Medio)", "1/3 (Tercillo)", "1/4 (Cuarto)", "1/8 (Octavo)" };
        private readonly float[] snapValues = { 0f, 1f, 0.5f, 1f/3f, 0.25f, 0.125f };
        private int selectedSnapIndex = 4; 

        private List<GameObject> availableMinigamePrefabs = new List<GameObject>();
        private string[] minigameNames = new string[0];

        private class PreviewEvent
        {
            public BeatmapEvent data;
            public bool hasFiredPreWarning = false;
            public bool hasFiredAction = false;
            public bool isCueActive = false;
            public bool isHolding = false;

            public int nextWarningBeatToFire = -999;
            public float nextHoldTickToFire = -999f;
        }
        
        private List<PreviewEvent> previewEvents = new List<PreviewEvent>();
        private GameObject activePreviewGO;
        private MinigameBase activePreviewMinigame;
        private Dictionary<KeyCode, bool> keyStates = new Dictionary<KeyCode, bool>();

        [MenuItem("Window/Rhythm Health/Beatmap Editor")]
        public static void ShowWindow()
        {
            BeatmapEditorWindow window = GetWindow<BeatmapEditorWindow>("Beatmap Editor");
            window.minSize = new Vector2(600, 700);
            window.Show();
        }

        private void OnEnable()
        {
            if (currentBeatmap != null)
            {
                serializedBeatmap = new SerializedObject(currentBeatmap);
                eventsProperty = serializedBeatmap.FindProperty("events");
            }
            RefreshMinigamePrefabs(); 
        }

        private void RefreshMinigamePrefabs()
        {
            availableMinigamePrefabs.Clear();
            List<string> namesList = new List<string> { "Ninguno" };

            string[] guids = AssetDatabase.FindAssets("t:Prefab");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                
                if (prefab != null && prefab.GetComponent<MinigameBase>() != null)
                {
                    availableMinigamePrefabs.Add(prefab);
                    namesList.Add(prefab.name);
                }
            }
            minigameNames = namesList.ToArray();
        }

        private void OnGUI()
        {
            Event e = Event.current;
            
            // --- DETECTAR BORRADO RAPIDO CON TECLADO ---
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace))
            {
                if (selectedEvents.Count > 0 && currentBeatmap != null && currentBeatmap.events != null)
                {
                    Undo.RecordObject(currentBeatmap, "Borrar Eventos");
                    selectedEvents.Sort();
                    selectedEvents.Reverse(); // Borrar de atrás hacia adelante para no arruinar los índices
                    foreach (int idx in selectedEvents)
                    {
                        if (idx >= 0 && idx < currentBeatmap.events.Count)
                            currentBeatmap.events.RemoveAt(idx);
                    }
                    selectedEvents.Clear();
                    isolatedEventIndex = -1;
                    EditorUtility.SetDirty(currentBeatmap);
                    if (serializedBeatmap != null) serializedBeatmap.Update();
                    e.Use();
                    return; // Evita errores visuales deteniendo la renderización en este frame
                }
            }

            if (e != null && e.isKey)
            {
                if (e.type == EventType.KeyDown) keyStates[e.keyCode] = true;
                else if (e.type == EventType.KeyUp) keyStates[e.keyCode] = false;
                
                if (isPlaying && !autoplayMode) e.Use(); 
            }

            mainScrollPos = EditorGUILayout.BeginScrollView(mainScrollPos);

            GUILayout.Label("Gestión de Nivel", EditorStyles.boldLabel);
            currentBeatmap = (BeatmapData)EditorGUILayout.ObjectField("Nivel a Editar", currentBeatmap, typeof(BeatmapData), false);

            if (currentBeatmap != null)
            {
                if (serializedBeatmap == null || serializedBeatmap.targetObject != currentBeatmap)
                {
                    serializedBeatmap = new SerializedObject(currentBeatmap);
                    eventsProperty = serializedBeatmap.FindProperty("events");
                }

                EditorGUILayout.Space();
                DrawBeatmapSettings();
                EditorGUILayout.Space();
                
                DrawPlaybackControls();
                DrawTimelineUX();       
                
                DrawCustomEventsList(); 
            }
            else
            {
                EditorGUILayout.HelpBox("Asigna o crea un archivo BeatmapData para empezar a editar.", MessageType.Info);
            }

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
            GUILayout.Label("Controles de Reproducción y Búsqueda", EditorStyles.boldLabel);
            metronomeTickClip = (AudioClip)EditorGUILayout.ObjectField("Sonido Metrónomo", metronomeTickClip, typeof(AudioClip), false);
            
            GUILayout.BeginHorizontal();
            useMetronome = EditorGUILayout.Toggle("Activar Metrónomo", useMetronome, GUILayout.Width(200));
            autoplayMode = EditorGUILayout.Toggle("Modo Autoplay (IA Perfecta)", autoplayMode);
            GUILayout.EndHorizontal();

            if (!autoplayMode && isPlaying)
            {
                EditorGUILayout.HelpBox("MODO JUGABLE ACTIVO: Haz clic en esta ventana para enfocarla.\n[ESPACIO] = Pose W  |  [T] = Pose T  |  [Y] = Pose Y", MessageType.Warning);
            }

            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            
            GUI.backgroundColor = isPlaying ? Color.green : Color.white;
            if (GUILayout.Button("▶ Play", GUILayout.Height(30))) 
            {
                if (!isPlaying) {
                    lastStartedBeat = playheadBeat;
                    StartPreviewFrom(playheadBeat);
                }
            }
            GUI.backgroundColor = Color.white;

            GUI.enabled = isPlaying; 
            GUI.backgroundColor = isPaused ? Color.yellow : Color.white;
            if (GUILayout.Button("⏸ Pausa", GUILayout.Height(30))) 
            {
                if (isPlaying) PausePreview();
            }
            GUI.backgroundColor = Color.white;
            GUI.enabled = true; 

            GUI.enabled = isPlaying || isPaused || playheadBeat != 0f; 
            if (GUILayout.Button("⏹ Stop (Volver)", GUILayout.Height(30))) 
            {
                StopPreview();
                playheadBeat = lastStartedBeat; 
                Repaint();
            }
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
            
            EditorGUILayout.HelpBox("CONTROLES: [Arrastrar Caja] Multi-selección | [Suprimir] Borrar | [Clic Derecho] Aislar Propiedades", MessageType.Info);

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

            float basePixelsPerBeat = viewRect.width / 20f;
            float contentWidth = Mathf.Max(viewRect.width, basePixelsPerBeat * totalBeats * timelineZoom);
            Rect contentRect = new Rect(0, 0, contentWidth, viewRect.height - 20f);

            timelineScrollPos = GUI.BeginScrollView(viewRect, timelineScrollPos, contentRect);
            EditorGUI.DrawRect(new Rect(0, 0, contentWidth, contentRect.height), new Color(0.12f, 0.12f, 0.12f));

            Rect rulerRect = new Rect(0, 0, contentWidth, 20f);
            EditorGUI.DrawRect(rulerRect, new Color(0.18f, 0.18f, 0.18f));

            float pixelsPerBeat = contentWidth / totalBeats;
            for (int i = 0; i <= totalBeats; i++)
            {
                float xPos = i * pixelsPerBeat;
                EditorGUI.DrawRect(new Rect(xPos, 20, 1, contentRect.height - 20), new Color(1f, 1f, 1f, 0.15f)); 
                EditorGUI.DrawRect(new Rect(xPos, 15, 1, 5), Color.white); 
                GUI.Label(new Rect(xPos + 3, 2, 40, 15), i.ToString(), EditorStyles.miniLabel);
                
                if (i < totalBeats && pixelsPerBeat > 25f) 
                    EditorGUI.DrawRect(new Rect(xPos + (pixelsPerBeat/2), 20, 1, contentRect.height - 20), new Color(1f, 1f, 1f, 0.05f));
            }

            List<Rect> drawnRects = new List<Rect>();
            if (currentBeatmap.events != null)
            {
                for (int i = 0; i < currentBeatmap.events.Count; i++)
                {
                    var ev = currentBeatmap.events[i];
                    float normalizedPos = ev.targetBeat / totalBeats;
                    
                    if (normalizedPos >= 0 && normalizedPos <= 1f)
                    {
                        bool isFixedSize = !ev.isStretchable;
                        float eventLengthInBeats = isFixedSize ? 0.5f : ev.lengthInBeats;
                        
                        float ex = normalizedPos * contentWidth;
                        float boxWidth = Mathf.Max((eventLengthInBeats / totalBeats) * contentWidth, 10f);
                        Rect evRect = new Rect(ex, contentRect.height - 25f, boxWidth, 20f);

                        int safety = 0;
                        while (drawnRects.Any(r => r.Overlaps(evRect)) && safety < 10) { evRect.y -= 22f; safety++; }
                        drawnRects.Add(evRect);

                        Color evColor = Color.white;
                        if (ev.type == BeatmapEventType.MinigameBlock) evColor = (ev.blockID == "SwitchGame") ? Color.cyan : Color.green;
                        else if (ev.type == BeatmapEventType.ChangeBPM) evColor = Color.magenta;
                        else if (ev.type == BeatmapEventType.ChangeVolume) evColor = new Color(1f, 0.5f, 0f);

                        if (draggingEventIndex == i || resizingEventIndex == i) evColor = Color.white; 

                        // Resaltado de multi-selección
                        if (selectedEvents.Contains(i)) {
                            EditorGUI.DrawRect(new Rect(evRect.x - 2, evRect.y - 2, evRect.width + 4, evRect.height + 4), Color.yellow);
                        }

                        EditorGUI.DrawRect(evRect, evColor);
                        if (ev.isStretchable)
                        {
                            Rect handleRect = new Rect(evRect.xMax - 5f, evRect.y, 5f, evRect.height);
                            EditorGUI.DrawRect(handleRect, new Color(1f, 1f, 1f, 0.5f));
                            EditorGUIUtility.AddCursorRect(handleRect, MouseCursor.ResizeHorizontal);
                        }
                    }
                    else { drawnRects.Add(new Rect(-100, -100, 0, 0)); }
                }
            }

            // Dibujar la caja de selección si estamos arrastrando en vacío
            if (isDragSelecting)
            {
                EditorGUI.DrawRect(dragSelectRect, new Color(0.2f, 0.6f, 1f, 0.3f));
            }

            int controlID = GUIUtility.GetControlID(FocusType.Passive);
            
            // Buscar (Scrubbing) en la regla superior
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0 && rulerRect.Contains(e.mousePosition))
            {
                float clickedBeat = (e.mousePosition.x / contentWidth) * totalBeats;
                float snapVal = snapValues[selectedSnapIndex];
                if (snapVal > 0f) clickedBeat = Mathf.Round(clickedBeat / snapVal) * snapVal;
                
                playheadBeat = Mathf.Clamp(clickedBeat, 0f, totalBeats);
                
                if (isPlaying && e.type == EventType.MouseDown) StartPreviewFrom(playheadBeat); 
                
                GUIUtility.hotControl = controlID;
                e.Use();
            }
            
            switch (e.type)
            {
                case EventType.MouseDown:
                    if (contentRect.Contains(e.mousePosition) && !rulerRect.Contains(e.mousePosition))
                    {
                        // Clic Derecho = Aislar (Filtro)
                        if (e.button == 1)
                        {
                            for (int i = drawnRects.Count - 1; i >= 0; i--)
                            {
                                if (drawnRects[i].Contains(e.mousePosition))
                                {
                                    if (isolatedEventIndex == i) isolatedEventIndex = -1; // Quitar filtro
                                    else isolatedEventIndex = i; // Aislar
                                    e.Use();
                                    break;
                                }
                            }
                        }
                        // Clic Izquierdo = Mover / Seleccionar
                        else if (e.button == 0) 
                        {
                            bool clickedOnEvent = false;
                            for (int i = drawnRects.Count - 1; i >= 0; i--)
                            {
                                var ev = currentBeatmap.events[i];
                                if (ev.isStretchable && new Rect(drawnRects[i].xMax - 10f, drawnRects[i].y, 10f, 20f).Contains(e.mousePosition))
                                {
                                    resizingEventIndex = i; GUIUtility.hotControl = controlID; e.Use(); clickedOnEvent = true; break;
                                }
                                if (drawnRects[i].Contains(e.mousePosition))
                                {
                                    draggingEventIndex = i;
                                    // Si no estaba seleccionado, limpiar y seleccionar este
                                    if (!selectedEvents.Contains(i)) {
                                        if (!e.shift && !e.control) selectedEvents.Clear();
                                        selectedEvents.Add(i);
                                    }
                                    GUIUtility.hotControl = controlID; e.Use(); clickedOnEvent = true; break;
                                }
                            }

                            // Si hicimos clic en el vacío, iniciar cuadro de selección
                            if (!clickedOnEvent)
                            {
                                if (!e.shift && !e.control) selectedEvents.Clear();
                                isDragSelecting = true;
                                dragSelectStartPos = e.mousePosition;
                                dragSelectRect = new Rect(dragSelectStartPos, Vector2.zero);
                                GUIUtility.hotControl = controlID;
                                e.Use();
                            }
                        }
                    }
                    break;
                case EventType.MouseDrag:
                    if (isDragSelecting && GUIUtility.hotControl == controlID)
                    {
                        dragSelectRect = new Rect(
                            Mathf.Min(dragSelectStartPos.x, e.mousePosition.x),
                            Mathf.Min(dragSelectStartPos.y, e.mousePosition.y),
                            Mathf.Abs(e.mousePosition.x - dragSelectStartPos.x),
                            Mathf.Abs(e.mousePosition.y - dragSelectStartPos.y)
                        );
                        Repaint();
                        e.Use();
                    }
                    else if (GUIUtility.hotControl == controlID && resizingEventIndex != -1)
                    {
                        Undo.RecordObject(currentBeatmap, "Resize Event");
                        float snapVal = snapValues[selectedSnapIndex];
                        float rightEdgeBeat = (e.mousePosition.x / contentWidth) * totalBeats;
                        if (snapVal > 0f) rightEdgeBeat = Mathf.Round(rightEdgeBeat / snapVal) * snapVal;
                        currentBeatmap.events[resizingEventIndex].lengthInBeats = Mathf.Max(snapVal > 0f ? snapVal : 0.1f, rightEdgeBeat - currentBeatmap.events[resizingEventIndex].targetBeat); 
                        EditorUtility.SetDirty(currentBeatmap); Repaint(); e.Use();
                    }
                    else if (GUIUtility.hotControl == controlID && draggingEventIndex != -1)
                    {
                        Undo.RecordObject(currentBeatmap, "Move Event");
                        float snapVal = snapValues[selectedSnapIndex];
                        float newBeat = (e.mousePosition.x / contentWidth) * totalBeats;
                        if (snapVal > 0f) newBeat = Mathf.Round(newBeat / snapVal) * snapVal;
                        
                        // Movemos todos los seleccionados en bloque
                        float deltaBeat = newBeat - currentBeatmap.events[draggingEventIndex].targetBeat;
                        if (deltaBeat != 0f)
                        {
                            bool canMoveAll = true;
                            foreach(int idx in selectedEvents) {
                                if (currentBeatmap.events[idx].targetBeat + deltaBeat < 0) { canMoveAll = false; break; }
                            }

                            if (canMoveAll) {
                                foreach(int idx in selectedEvents) {
                                    currentBeatmap.events[idx].targetBeat += deltaBeat;
                                }
                                EditorUtility.SetDirty(currentBeatmap); Repaint();
                            }
                        }
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == controlID)
                    {
                        if (isDragSelecting)
                        {
                            for (int i = 0; i < drawnRects.Count; i++)
                            {
                                if (dragSelectRect.Overlaps(drawnRects[i]))
                                {
                                    if (!selectedEvents.Contains(i)) selectedEvents.Add(i);
                                }
                            }
                            isDragSelecting = false;
                        }
                        else
                        {
                            // Al soltar el arrastre, re-ordenamos la lista pero conservamos la selección correcta
                            List<BeatmapEvent> selectedRefs = selectedEvents.Select(idx => currentBeatmap.events[idx]).ToList();
                            BeatmapEvent isolatedRef = isolatedEventIndex != -1 ? currentBeatmap.events[isolatedEventIndex] : null;

                            currentBeatmap.events.Sort((a, b) => a.targetBeat.CompareTo(b.targetBeat));
                            
                            selectedEvents.Clear();
                            for (int i = 0; i < currentBeatmap.events.Count; i++) {
                                if (selectedRefs.Contains(currentBeatmap.events[i])) selectedEvents.Add(i);
                                if (isolatedRef != null && currentBeatmap.events[i] == isolatedRef) isolatedEventIndex = i;
                            }
                        }

                        draggingEventIndex = -1; resizingEventIndex = -1; GUIUtility.hotControl = 0;
                        EditorUtility.SetDirty(currentBeatmap); Repaint(); e.Use();
                    }
                    break;
            }

            float playheadPos = playheadBeat / totalBeats;
            if (playheadPos >= 0 && playheadPos <= 1f) 
            {
                float px = playheadPos * contentWidth;
                EditorGUI.DrawRect(new Rect(px, 0, 2f, contentRect.height), Color.red); 
                
                Vector3[] triangle = new Vector3[] { new Vector3(px - 6, 0, 0), new Vector3(px + 6, 0, 0), new Vector3(px, 12, 0) };
                Handles.color = Color.red;
                Handles.DrawAAConvexPolygon(triangle);
            }
            
            GUI.EndScrollView();
        }

        private void DrawCustomEventsList()
        {
            if (serializedBeatmap == null || eventsProperty == null) return;

            EditorGUILayout.Space();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Coreografía (Eventos del Nivel)", EditorStyles.boldLabel);
            if (GUILayout.Button("↻ Recargar Minijuegos", GUILayout.Width(150))) RefreshMinigamePrefabs();
            GUILayout.EndHorizontal();
            
            GUILayout.BeginHorizontal();
            GUILayout.Label("<color=#00FFFF>■ Switch Game</color>", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.Label("<color=#00FF00>■ Action Block</color>", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.Label("<color=#FF00FF>■ Sys BPM</color>", new GUIStyle(GUI.skin.label) { richText = true });
            GUILayout.EndHorizontal();

            EditorGUILayout.Space();
            serializedBeatmap.Update();

            if (GUILayout.Button("➕ Añadir Nuevo Evento", GUILayout.Height(30)))
            {
                eventsProperty.arraySize++;
                var newEv = eventsProperty.GetArrayElementAtIndex(eventsProperty.arraySize - 1);
                newEv.FindPropertyRelative("targetBeat").floatValue = playheadBeat; 
                newEv.FindPropertyRelative("lengthInBeats").floatValue = 0.5f;
                newEv.FindPropertyRelative("type").enumValueIndex = (int)BeatmapEventType.MinigameBlock;
                serializedBeatmap.ApplyModifiedProperties();
                currentBeatmap.events.Sort((a, b) => a.targetBeat.CompareTo(b.targetBeat));
                serializedBeatmap.Update();
                
                isolatedEventIndex = -1; // Quitamos el filtro para poder ver el nuevo evento
            }

            EditorGUILayout.Space();

            // --- MAGIA UI: LÓGICA DE AISLAMIENTO (FILTRO) ---
            if (isolatedEventIndex != -1 && isolatedEventIndex < eventsProperty.arraySize)
            {
                EditorGUILayout.BeginVertical("helpbox");
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label($"🔍 Mostrando Bloque Aislado (Doble Clic / Clic Derecho para salir)", EditorStyles.boldLabel);
                if (GUILayout.Button("❌ Quitar Filtro", GUILayout.Width(120))) {
                    isolatedEventIndex = -1;
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                EditorGUILayout.Space();
            }
            else if (isolatedEventIndex >= eventsProperty.arraySize) 
            {
                isolatedEventIndex = -1; // Seguro anti-bugs
            }

            int startIndex = isolatedEventIndex != -1 ? isolatedEventIndex : 0;
            int endIndex = isolatedEventIndex != -1 ? isolatedEventIndex + 1 : eventsProperty.arraySize;

            for (int i = startIndex; i < endIndex; i++)
            {
                SerializedProperty evProp = eventsProperty.GetArrayElementAtIndex(i);
                SerializedProperty targetBeatProp = evProp.FindPropertyRelative("targetBeat");
                SerializedProperty typeProp = evProp.FindPropertyRelative("type");

                int safeEnumIndex = Mathf.Clamp(typeProp.enumValueIndex, 0, typeProp.enumDisplayNames.Length - 1);
                if (typeProp.enumValueIndex != safeEnumIndex) typeProp.enumValueIndex = safeEnumIndex; 
                
                string evName = typeProp.enumDisplayNames[safeEnumIndex];

                if (typeProp.enumValueIndex == (int)BeatmapEventType.MinigameBlock)
                {
                    string bid = evProp.FindPropertyRelative("blockID").stringValue;
                    evName = string.IsNullOrEmpty(bid) ? "Bloque Vacío" : bid;
                }
                
                Rect rect = EditorGUILayout.GetControlRect();
                evProp.isExpanded = EditorGUI.Foldout(new Rect(rect.x, rect.y, rect.width - 60, rect.height), evProp.isExpanded, $"[{targetBeatProp.floatValue:F2}] {evName}", true);
                
                GUI.backgroundColor = new Color(0.9f, 0.3f, 0.3f);
                if (GUI.Button(new Rect(rect.xMax - 55, rect.y, 55, rect.height), "Borrar"))
                {
                    eventsProperty.DeleteArrayElementAtIndex(i); 
                    if (isolatedEventIndex == i) isolatedEventIndex = -1;
                    if (isolatedEventIndex > i) isolatedEventIndex--; 
                    i--; 
                    GUI.backgroundColor = Color.white; 
                    continue;
                }
                GUI.backgroundColor = Color.white;

                if (evProp.isExpanded)
                {
                    EditorGUI.indentLevel++;
                    EditorGUILayout.PropertyField(targetBeatProp, new GUIContent("Start Beat"));
                    EditorGUILayout.PropertyField(typeProp, new GUIContent("Tipo de Evento"));
                    
                    BeatmapEventType evType = (BeatmapEventType)typeProp.enumValueIndex;
                    EditorGUILayout.Space(5);
                    
                    if (evType == BeatmapEventType.MinigameBlock) 
                    {
                        SerializedProperty prefabProp = evProp.FindPropertyRelative("minigamePrefab");
                        int currentIndex = (prefabProp.objectReferenceValue != null) ? availableMinigamePrefabs.IndexOf((GameObject)prefabProp.objectReferenceValue) + 1 : 0;

                        int newIndex = EditorGUILayout.Popup("1. Seleccionar Minijuego", currentIndex, minigameNames);
                        if (newIndex != currentIndex)
                        {
                            prefabProp.objectReferenceValue = (newIndex == 0) ? null : availableMinigamePrefabs[newIndex - 1];
                            evProp.FindPropertyRelative("blockID").stringValue = ""; 
                        }
                        
                        if (prefabProp.objectReferenceValue != null)
                        {
                            MinigameBase mg = ((GameObject)prefabProp.objectReferenceValue).GetComponent<MinigameBase>();
                            if (mg != null) 
                            {
                                List<MinigameBlockDef> blocks = mg.GetAvailableBlocks();
                                
                                if (blocks != null && blocks.Count > 0)
                                {
                                    SerializedProperty blockIDProp = evProp.FindPropertyRelative("blockID");
                                    List<string> blockDisplayNames = blocks.Select(b => b.displayName).ToList();
                                    int currentBlockIdx = Mathf.Max(0, blocks.FindIndex(b => b.blockID == blockIDProp.stringValue));
                                    
                                    int newBlockIdx = EditorGUILayout.Popup("2. Bloque a Ejecutar", currentBlockIdx, blockDisplayNames.ToArray());
                                    MinigameBlockDef selectedBlock = blocks[newBlockIdx];
                                    
                                    blockIDProp.stringValue = selectedBlock.blockID;
                                    evProp.FindPropertyRelative("isStretchable").boolValue = selectedBlock.hasDuration;
                                    evProp.FindPropertyRelative("requiresInput").boolValue = selectedBlock.demandsInput;

                                    EditorGUILayout.Space();
                                    
                                    if (selectedBlock.hasDuration)
                                        EditorGUILayout.PropertyField(evProp.FindPropertyRelative("lengthInBeats"), new GUIContent("Duración (Beats)"));
                                    
                                    if (selectedBlock.demandsInput)
                                    {
                                        EditorGUILayout.PropertyField(evProp.FindPropertyRelative("preWarningBeats"), new GUIContent("Aviso Previo (Beats)"));
                                        EditorGUILayout.PropertyField(evProp.FindPropertyRelative("tolerance"), new GUIContent("Tolerancia de Error (+/-)"));
                                        
                                        if (selectedBlock.forcedPose != PlayerAction.Reposo)
                                        {
                                            evProp.FindPropertyRelative("expectedPose").enumValueIndex = (int)selectedBlock.forcedPose;
                                            GUILayout.Label($"Pose Forzada por Bloque: {selectedBlock.forcedPose}", EditorStyles.helpBox);
                                        }
                                        else
                                            EditorGUILayout.PropertyField(evProp.FindPropertyRelative("expectedPose"), new GUIContent("Pose a Realizar"));
                                    }

                                    SerializedProperty paramsProp = evProp.FindPropertyRelative("parameters");
                                    if (selectedBlock.expectedParameters != null && selectedBlock.expectedParameters.Count > 0)
                                    {
                                        EditorGUILayout.Space();
                                        EditorGUILayout.LabelField("▼ Variables Únicas del Bloque", EditorStyles.boldLabel);
                                        EditorGUI.indentLevel++;

                                        if (paramsProp.arraySize != selectedBlock.expectedParameters.Count)
                                            paramsProp.arraySize = selectedBlock.expectedParameters.Count;

                                        for (int p = 0; p < selectedBlock.expectedParameters.Count; p++)
                                        {
                                            var expParam = selectedBlock.expectedParameters[p];
                                            SerializedProperty paramItem = paramsProp.GetArrayElementAtIndex(p);

                                            paramItem.FindPropertyRelative("key").stringValue = expParam.key;

                                            if (expParam.type == BlockParamDef.Type.Int)
                                            {
                                                SerializedProperty valProp = paramItem.FindPropertyRelative("intValue");
                                                valProp.intValue = EditorGUILayout.IntField(expParam.name, valProp.intValue);
                                            }
                                            else if (expParam.type == BlockParamDef.Type.Float)
                                            {
                                                SerializedProperty valProp = paramItem.FindPropertyRelative("floatValue");
                                                valProp.floatValue = EditorGUILayout.FloatField(expParam.name, valProp.floatValue);
                                            }
                                            else if (expParam.type == BlockParamDef.Type.String)
                                            {
                                                SerializedProperty valProp = paramItem.FindPropertyRelative("stringValue");
                                                valProp.stringValue = EditorGUILayout.TextField(expParam.name, valProp.stringValue);
                                            }
                                        }
                                        EditorGUI.indentLevel--;
                                    }
                                    else
                                    {
                                        paramsProp.arraySize = 0; 
                                    }
                                }
                            }
                        }
                    }
                    else if (evType == BeatmapEventType.ChangeBPM || evType == BeatmapEventType.ChangeVolume) 
                    {
                        string labelStr = (evType == BeatmapEventType.ChangeBPM) ? "Nuevo BPM (Ej: 140)" : "Nuevo Volumen (0 a 1)";
                        EditorGUILayout.PropertyField(evProp.FindPropertyRelative("systemTargetValue"), new GUIContent(labelStr));
                        evProp.FindPropertyRelative("isStretchable").boolValue = false;
                    }

                    EditorGUILayout.Space(10);
                    EditorGUI.indentLevel--;
                }
            }
            serializedBeatmap.ApplyModifiedProperties();
        }

        private float CalculateCurrentBeat() 
        {
            if (!isPlaying || previewSource == null) return playheadBeat;
            
            float offsetSeconds = currentBeatmap.firstBeatOffset / 1000f;
            float secPerBeat = 60f / currentActiveBPM;
            return (previewSource.time - offsetSeconds) / secPerBeat;
        }

        private void StartPreviewFrom(float startBeat) 
        {
            if (currentBeatmap == null || currentBeatmap.musicClip == null) return;
            
            if (previewSource == null) { 
                GameObject go = new GameObject("[BeatmapEditor_Audio]"); 
                go.hideFlags = HideFlags.HideAndDontSave; 
                previewSource = go.AddComponent<AudioSource>(); 
                tickSource = go.AddComponent<AudioSource>(); 
            }

            if (activePreviewGO != null) { DestroyImmediate(activePreviewGO); activePreviewGO = null; activePreviewMinigame = null; }
            previewEvents.Clear();
            keyStates.Clear();

            previewSource.clip = currentBeatmap.musicClip; 
            tickSource.clip = metronomeTickClip;
            
            float secPerBeat = 60f / currentBeatmap.bpm;
            float offsetSeconds = currentBeatmap.firstBeatOffset / 1000f;
            float startTimeInSeconds = (startBeat * secPerBeat) + offsetSeconds;
            
            startTimeInSeconds = Mathf.Clamp(startTimeInSeconds, 0f, previewSource.clip.length);
            
            previewSource.time = startTimeInSeconds;
            previewSource.Play(); 
            
            dspStartTime = AudioSettings.dspTime; 
            currentActiveBPM = currentBeatmap.bpm;
            accumulatedBeats = startBeat;
            
            isPlaying = true; 
            isPaused = false;

            nextBeatToTick = Mathf.CeilToInt(startBeat);

            if (currentBeatmap.events != null)
            {
                BeatmapEvent lastSwitch = currentBeatmap.events.LastOrDefault(e => e.type == BeatmapEventType.MinigameBlock && e.blockID == "SwitchGame" && e.targetBeat <= startBeat);
                if (lastSwitch != null && lastSwitch.minigamePrefab != null) 
                {
                    activePreviewGO = Instantiate(lastSwitch.minigamePrefab);
                    activePreviewGO.hideFlags = HideFlags.HideAndDontSave; 
                    
                    var awakeMethod = activePreviewGO.GetComponent<MinigameBase>().GetType().GetMethod("Awake", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (awakeMethod != null) awakeMethod.Invoke(activePreviewGO.GetComponent<MinigameBase>(), null);
                    
                    activePreviewMinigame = activePreviewGO.GetComponent<MinigameBase>();
                    if (activePreviewMinigame != null) {
                        activePreviewMinigame.OnPreLoad();
                        activePreviewMinigame.OnStart(); 
                        
                        // NUEVO: Le avisamos al minijuego que empezamos una previsualización
                        activePreviewMinigame.OnPreviewStart();
                    }
                }

                foreach (var ev in currentBeatmap.events)
                {
                    var pEvent = new PreviewEvent { data = ev };
                    
                    if (startBeat >= ev.targetBeat + (ev.isStretchable ? ev.lengthInBeats : 0.1f)) {
                        pEvent.hasFiredAction = true;
                        pEvent.hasFiredPreWarning = true;
                    }
                    else if (ev.isStretchable && startBeat >= ev.targetBeat && startBeat < ev.targetBeat + ev.lengthInBeats) {
                        pEvent.hasFiredAction = true;
                        pEvent.hasFiredPreWarning = true;
                        pEvent.isHolding = true;
                        pEvent.isCueActive = true;
                        pEvent.nextHoldTickToFire = Mathf.Round(startBeat * 2f) / 2f;
                        if (pEvent.nextHoldTickToFire < startBeat) pEvent.nextHoldTickToFire += 0.5f;
                    }
                    else if (startBeat >= ev.targetBeat - ev.preWarningBeats && startBeat < ev.targetBeat) {
                        pEvent.hasFiredPreWarning = true;
                        pEvent.nextWarningBeatToFire = Mathf.CeilToInt(startBeat);
                    }

                    previewEvents.Add(pEvent);
                }
            }

            GUI.FocusControl(null); 
            EditorApplication.update -= EditorUpdateLogic;
            EditorApplication.update += EditorUpdateLogic;
        }

        private void PausePreview() 
        {
            isPlaying = false;
            isPaused = true;
            EditorApplication.update -= EditorUpdateLogic;
            
            if (previewSource != null) previewSource.Stop(); 
            
            // NUEVO: Le avisamos al minijuego que se pausó el preview antes de destruirlo
            if (activePreviewMinigame != null) activePreviewMinigame.OnPreviewStop();

            if (activePreviewGO != null) { DestroyImmediate(activePreviewGO); activePreviewGO = null; activePreviewMinigame = null; }
            previewEvents.Clear();
            Repaint();
        }

        private void StopPreview() 
        {
            isPlaying = false;
            isPaused = false;
            EditorApplication.update -= EditorUpdateLogic;
            if (previewSource != null) { DestroyImmediate(previewSource.gameObject); previewSource = null; tickSource = null; }
            
            // NUEVO: Le avisamos al minijuego que se detuvo el preview antes de destruirlo
            if (activePreviewMinigame != null) activePreviewMinigame.OnPreviewStop();

            if (activePreviewGO != null) { DestroyImmediate(activePreviewGO); activePreviewGO = null; activePreviewMinigame = null; }
            previewEvents.Clear();
            keyStates.Clear();
            Repaint();
        }

        private PlayerAction GetSimulatedPlayerAction()
        {
            if (keyStates.TryGetValue(KeyCode.Space, out bool space) && space) return PlayerAction.Pose_W;
            if (keyStates.TryGetValue(KeyCode.T, out bool t) && t) return PlayerAction.Pose_T;
            if (keyStates.TryGetValue(KeyCode.Y, out bool y) && y) return PlayerAction.Pose_Y;
            if (keyStates.TryGetValue(KeyCode.LeftArrow, out bool l) && l) return PlayerAction.Giro_Izq;
            if (keyStates.TryGetValue(KeyCode.RightArrow, out bool r) && r) return PlayerAction.Giro_Der;
            return PlayerAction.Reposo;
        }

        private void EditorUpdateLogic() 
        {
            if (!isPlaying || previewSource == null) return;
            
            if (!previewSource.isPlaying) 
            { 
                PausePreview(); 
                return; 
            }
            
            playheadBeat = CalculateCurrentBeat();
            float currentBeat = playheadBeat;
            
            if (currentBeatmap.events != null) {
                foreach (var ev in currentBeatmap.events) {
                    if (currentBeat >= ev.targetBeat && currentBeat < ev.targetBeat + 0.1f) {
                        if (ev.type == BeatmapEventType.ChangeVolume) previewSource.volume = ev.systemTargetValue; 
                        else if (ev.type == BeatmapEventType.ChangeBPM && ev.systemTargetValue != currentActiveBPM) {
                            currentActiveBPM = ev.systemTargetValue;
                        }
                    }
                }
            }

            float secPerBeat = 60f / currentActiveBPM;
            double currentDspTime = AudioSettings.dspTime;
            float exactBeatExpected = accumulatedBeats + (float)(currentDspTime - dspStartTime) / secPerBeat;

            while (useMetronome && nextBeatToTick <= exactBeatExpected + 0.1f) {
                double preciseTickTime = dspStartTime + ((nextBeatToTick - accumulatedBeats) * secPerBeat);
                if (tickSource != null && tickSource.clip != null) tickSource.PlayScheduled(Mathf.Max((float)currentDspTime, (float)preciseTickTime));
                nextBeatToTick++; 
            }

            ProcessPreviewEvents(currentBeat);
            Repaint(); 
        }

        private void ProcessPreviewEvents(float currentBeat)
        {
            foreach (var pEvent in previewEvents)
            {
                if (pEvent.data.type != BeatmapEventType.MinigameBlock) continue;

                float warningBeat = pEvent.data.targetBeat - pEvent.data.preWarningBeats;
                
                if (!pEvent.hasFiredPreWarning && currentBeat >= warningBeat)
                {
                    pEvent.hasFiredPreWarning = true;
                    pEvent.nextWarningBeatToFire = Mathf.CeilToInt(warningBeat);

                    if (pEvent.data.blockID == "SwitchGame")
                    {
                        if (pEvent.data.minigamePrefab != null)
                        {
                            if (activePreviewGO != null) DestroyImmediate(activePreviewGO);
                            activePreviewGO = Instantiate(pEvent.data.minigamePrefab);
                            activePreviewGO.hideFlags = HideFlags.HideAndDontSave; 
                            
                            var awakeMethod = activePreviewGO.GetComponent<MinigameBase>().GetType().GetMethod("Awake", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            if (awakeMethod != null) awakeMethod.Invoke(activePreviewGO.GetComponent<MinigameBase>(), null);

                            activePreviewMinigame = activePreviewGO.GetComponent<MinigameBase>();
                            if (activePreviewMinigame != null) 
                            {
                                activePreviewMinigame.OnPreLoad();
                                activePreviewMinigame.OnStart(); // Agregado para consistencia
                                // NUEVO: Avisamos al minijuego que entra a escena durante el scrub
                                activePreviewMinigame.OnPreviewStart();
                            }
                        }
                    }
                    else
                    {
                        if (pEvent.data.requiresInput) pEvent.isCueActive = true;
                        if (activePreviewMinigame != null) activePreviewMinigame.OnBlockWarning(pEvent.data.blockID, pEvent.data.parameters);
                    }
                }

                if (pEvent.hasFiredPreWarning && !pEvent.hasFiredAction)
                {
                    if (currentBeat >= pEvent.nextWarningBeatToFire)
                    {
                        int beatsLeft = Mathf.RoundToInt(pEvent.data.targetBeat - pEvent.nextWarningBeatToFire);
                        if (beatsLeft > 0 && activePreviewMinigame != null)
                        {
                            activePreviewMinigame.OnBlockBeatWarning(pEvent.data.blockID, beatsLeft, pEvent.data.parameters);
                        }
                        pEvent.nextWarningBeatToFire++;
                    }
                }

                if (!pEvent.hasFiredAction && currentBeat >= pEvent.data.targetBeat)
                {
                    pEvent.hasFiredAction = true;
                    if (pEvent.data.blockID == "SwitchGame")
                    {
                        if (activePreviewMinigame != null) activePreviewMinigame.OnStart();
                    }
                    else if (!pEvent.data.requiresInput)
                    {
                        if (activePreviewMinigame != null) activePreviewMinigame.ExecuteBlock(pEvent.data.blockID, pEvent.data.parameters);
                    }
                }

                if (pEvent.isCueActive && pEvent.data.requiresInput)
                {
                    if (autoplayMode)
                    {
                        if (currentBeat >= pEvent.data.targetBeat && !pEvent.isHolding)
                        {
                            if (pEvent.data.isStretchable)
                            {
                                pEvent.isHolding = true;
                                if (activePreviewMinigame != null) activePreviewMinigame.OnCueHoldStart(pEvent.data.blockID, TimingAccuracy.Perfect, pEvent.data.parameters);
                            }
                            else
                            {
                                pEvent.isCueActive = false;
                                if (activePreviewMinigame != null) activePreviewMinigame.OnCueSuccess(pEvent.data.blockID, TimingAccuracy.Perfect, pEvent.data.parameters);
                            }
                        }
                    }
                    else
                    {
                        PlayerAction currentAction = GetSimulatedPlayerAction();
                        if (!pEvent.isHolding)
                        {
                            float difference = Mathf.Abs(currentBeat - pEvent.data.targetBeat);
                            if (difference <= pEvent.data.tolerance)
                            {
                                if (currentAction == pEvent.data.expectedPose && currentAction != PlayerAction.Reposo)
                                {
                                    if (pEvent.data.isStretchable)
                                    {
                                        pEvent.isHolding = true;
                                        if (activePreviewMinigame != null) activePreviewMinigame.OnCueHoldStart(pEvent.data.blockID, TimingAccuracy.Perfect, pEvent.data.parameters);
                                    }
                                    else
                                    {
                                        pEvent.isCueActive = false;
                                        if (activePreviewMinigame != null) activePreviewMinigame.OnCueSuccess(pEvent.data.blockID, TimingAccuracy.Perfect, pEvent.data.parameters);
                                    }
                                }
                            }
                            else if (currentBeat > pEvent.data.targetBeat + pEvent.data.tolerance)
                            {
                                pEvent.isCueActive = false;
                                if (activePreviewMinigame != null) activePreviewMinigame.OnCueMiss(pEvent.data.blockID, pEvent.data.parameters);
                            }
                        }
                        else 
                        {
                            if (currentAction != pEvent.data.expectedPose)
                            {
                                pEvent.isHolding = false;
                                pEvent.isCueActive = false;
                                if (activePreviewMinigame != null) activePreviewMinigame.OnCueHoldDrop(pEvent.data.blockID, pEvent.data.parameters);
                            }
                        }
                    }
                }

                if (pEvent.isHolding && pEvent.data.isStretchable)
                {
                    if (pEvent.nextHoldTickToFire == -999f) 
                    {
                        pEvent.nextHoldTickToFire = Mathf.Round(currentBeat * 2f) / 2f;
                    }

                    if (currentBeat >= pEvent.nextHoldTickToFire)
                    {
                        float targetEndBeat = pEvent.data.targetBeat + pEvent.data.lengthInBeats;
                        float beatsLeftToRelease = targetEndBeat - pEvent.nextHoldTickToFire;
                        
                        if (beatsLeftToRelease > 0 && activePreviewMinigame != null)
                        {
                            activePreviewMinigame.OnCueHoldTick(pEvent.data.blockID, pEvent.nextHoldTickToFire, beatsLeftToRelease, pEvent.data.parameters);
                        }
                        pEvent.nextHoldTickToFire += 0.5f;
                    }

                    float totalDuration = pEvent.data.lengthInBeats;
                    float elapsed = currentBeat - pEvent.data.targetBeat;
                    
                    if (elapsed >= totalDuration)
                    {
                        pEvent.isHolding = false;
                        pEvent.isCueActive = false;
                        if (activePreviewMinigame != null) activePreviewMinigame.OnCueHoldComplete(pEvent.data.blockID, pEvent.data.parameters);
                    }
                    else
                    {
                        float progress = Mathf.Clamp01(elapsed / totalDuration);
                        if (activePreviewMinigame != null) activePreviewMinigame.OnCueHoldUpdate(pEvent.data.blockID, progress, pEvent.data.parameters);
                    }
                }
            }
        }

        private void OnDestroy() { StopPreview(); }
    }
}