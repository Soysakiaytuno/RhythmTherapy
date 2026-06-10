import cv2
import os
import random
import shutil
import time

# --- CONFIGURACIÓN DE RUTAS ---
# Directorio base para organizar el dataset
BASE_DIR = "dataset"
RAW_DIR = os.path.join(BASE_DIR, "raw")
TRAIN_DIR = os.path.join(BASE_DIR, "train")
VAL_DIR = os.path.join(BASE_DIR, "val")

# Definición de nuestras dos clases principales
CLASSES = ["reposo", "pose_w"]

# Crear la estructura de carpetas iniciales
for c in CLASSES:
    os.makedirs(os.path.join(RAW_DIR, c), exist_ok=True)

def obtener_siguiente_indice(clase):
    """
    Escanea la carpeta 'raw' de la clase elegida y devuelve el número correlativo
    para no sobrescribir fotos capturadas en sesiones anteriores.
    """
    ruta_clase = os.path.join(RAW_DIR, clase)
    archivos = [f for f in os.listdir(ruta_clase) if f.endswith('.jpg')]
    if not archivos:
        return 0
    
    indices = []
    for f in archivos:
        try:
            # Extraer el número del nombre del archivo (ej: reposo_142.jpg -> 142)
            num = int(f.split('_')[-1].split('.')[0])
            indices.append(num)
        except ValueError:
            continue
            
    return max(indices) + 1 if indices else 0

def particion_sagrada():
    """
    Implementa la regla 80/20 explicada en las guías de estudio.
    Toma las imágenes de la carpeta 'raw', las mezcla aleatoriamente y las distribuye
    en 'train' (80%) y 'val' (20%) para que el entrenamiento sea óptimo.
    """
    print("\n--- INICIANDO LA PARTICIÓN SAGRADA (80% Train / 20% Val) ---")
    
    # Limpiar particiones previas si existen para evitar duplicados residuales
    for folder in [TRAIN_DIR, VAL_DIR]:
        if os.path.exists(folder):
            shutil.rmtree(folder)
            
    for c in CLASSES:
        os.makedirs(os.path.join(TRAIN_DIR, c), exist_ok=True)
        os.makedirs(os.path.join(VAL_DIR, c), exist_ok=True)
        
        ruta_raw = os.path.join(RAW_DIR, c)
        imagenes = [f for f in os.listdir(ruta_raw) if f.endswith('.jpg')]
        
        if len(imagenes) < 10:
            print(f"⚠️ Advertencia: Pocas imágenes para la clase '{c}' ({len(imagenes)}). Captura más antes de particionar.")
            continue
            
        # Mezclar de forma aleatoria para evitar sesgos de captura correlativa
        random.shuffle(imagenes)
        
        limite_entrenamiento = int(len(imagenes) * 0.8)
        imagenes_train = imagenes[:limite_entrenamiento]
        imagenes_val = imagenes[limite_entrenamiento:]
        
        # Copiar archivos a sus respectivas carpetas
        for img in imagenes_train:
            shutil.copy(os.path.join(ruta_raw, img), os.path.join(TRAIN_DIR, c, img))
        for img in imagenes_val:
            shutil.copy(os.path.join(ruta_raw, img), os.path.join(VAL_DIR, c, img))
            
        print(f"✅ Clase '{c}': {len(imagenes_train)} para Entrenamiento | {len(imagenes_val)} para Validación.")
        
    print("--- PARTICIÓN COMPLETADA CON ÉXITO ---\n")

def main():
    # Inicializar captura de video (0 suele ser la cámara web integrada)
    cap = cv2.VideoCapture(0)
    
    if not cap.isOpened():
        print("❌ Error: No se pudo acceder a la cámara web.")
        return

    # Parámetros del capturador
    clase_activa_idx = 0  # 0 para 'reposo', 1 para 'pose_w'
    print("=== CAPTURADOR DE IMÁGENES NATIVO ===")
    print("Instrucciones de control en pantalla.")
    
    while True:
        ret, frame = cap.read()
        if not ret:
            print("❌ Error al recibir el fotograma de la cámara.")
            break
            
        # Espejar la imagen horizontalmente para que sea más intuitivo posar (efecto espejo)
        frame = cv2.flip(frame, 1)
        h, w, _ = frame.shape
        
        clase_actual = CLASSES[clase_activa_idx]
        
        # Contar cuántas imágenes tenemos almacenadas actualmente
        cant_reposo = len([f for f in os.listdir(os.path.join(RAW_DIR, "reposo")) if f.endswith('.jpg')])
        cant_pose_w = len([f for f in os.listdir(os.path.join(RAW_DIR, "pose_w")) if f.endswith('.jpg')])
        
        # --- DIBUJAR INTERFAZ DE USUARIO EN PANTALLA ---
        # Panel superior semi-transparente
        cv2.rectangle(frame, (0, 0), (w, 110), (0, 0, 0), -1)
        
        # Información de clase activa
        color_reposo = (0, 255, 0) if clase_actual == "reposo" else (180, 180, 180)
        color_pose_w = (0, 255, 0) if clase_actual == "pose_w" else (180, 180, 180)
        
        cv2.putText(frame, f"[1] REPOSO (Total: {cant_reposo})", (20, 30), 
                    cv2.FONT_HERSHEY_SIMPLEX, 0.6, color_reposo, 2)
        cv2.putText(frame, f"[2] POSE W (Total: {cant_pose_w})", (20, 60), 
                    cv2.FONT_HERSHEY_SIMPLEX, 0.6, color_pose_w, 2)
        
        # Instrucciones de teclas
        cv2.putText(frame, "TECLAS:", (w - 280, 25), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (255, 255, 255), 1)
        cv2.putText(frame, "- [C]: Captura foto unica", (w - 280, 45), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (200, 200, 200), 1)
        cv2.putText(frame, "- [R]: Rafaga rápida (100 fotos)", (w - 280, 65), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (200, 200, 200), 1)
        cv2.putText(frame, "- [S]: Particion Sagrada (80/20)", (w - 280, 85), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (100, 255, 255), 1)
        cv2.putText(frame, "- [Q]: Salir de la aplicacion", (w - 280, 105), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (0, 0, 255), 1)
        
        # Etiqueta de clase seleccionada actualmente
        cv2.putText(frame, f"Capturando en: {clase_actual.upper()}", (20, 100), 
                    cv2.FONT_HERSHEY_SIMPLEX, 0.7, (0, 255, 255), 2)
        
        # Renderizar frame
        cv2.imshow("Capturador de Dataset - Juego de Ritmo", frame)
        
        # Escuchar teclado
        key = cv2.waitKey(1) & 0xFF
        
        # Cambiar a Clase Reposo
        if key == ord('1'):
            clase_activa_idx = 0
            print("🟢 Clase seleccionada: REPOSO")
            
        # Cambiar a Clase Pose W
        elif key == ord('2'):
            clase_activa_idx = 1
            print("🟢 Clase seleccionada: POSE W")
            
        # Captura única
        elif key == ord('c') or key == ord('C'):
            idx = obtener_siguiente_indice(clase_actual)
            nombre_archivo = f"{clase_actual}_{idx}.jpg"
            ruta_guardado = os.path.join(RAW_DIR, clase_actual, nombre_archivo)
            cv2.imwrite(ruta_guardado, frame)
            print(f"📸 Foto única guardada: {nombre_archivo}")
            
        # Captura de Ráfaga Inteligente (100 fotos con variación recomendada en guías)
        elif key == ord('r') or key == ord('R'):
            print(f"\n🚀 Iniciando ráfaga de 100 imágenes para la clase: {clase_actual.upper()}")
            print("¡Muévete ligeramente, cambia distancias e inclinaciones para mayor robustez!")
            
            # Cuenta regresiva rápida en consola
            for i in range(3, 0, -1):
                print(f"Empieza en {i}...")
                time.sleep(0.6)
                
            for r in range(100):
                # Volver a leer para actualizar el fotograma actual
                ret_r, frame_r = cap.read()
                if not ret_r:
                    break
                frame_r = cv2.flip(frame_r, 1)
                
                idx = obtener_siguiente_indice(clase_actual)
                nombre_archivo = f"{clase_actual}_{idx}.jpg"
                ruta_guardado = os.path.join(RAW_DIR, clase_actual, nombre_archivo)
                cv2.imwrite(ruta_guardado, frame_r)
                
                # Visualización del progreso de la ráfaga
                preview = frame_r.copy()
                cv2.rectangle(preview, (50, h - 80), (w - 50, h - 30), (0, 0, 0), -1)
                cv2.putText(preview, f"Capturando rafaga: {r+1}/100 - {clase_actual.upper()}", 
                            (70, h - 50), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 255, 0), 2)
                cv2.imshow("Capturador de Dataset - Juego de Ritmo", preview)
                cv2.waitKey(80)  # ~80ms entre fotos para permitir variación espacial
                
            print(f"✅ Ráfaga de 100 imágenes completada con éxito.")
            
        # Ejecutar Partición Sagrada
        elif key == ord('s') or key == ord('S'):
            particion_sagrada()
            
        # Salir del programa
        elif key == ord('q') or key == ord('Q'):
            print("Saliendo del capturador de dataset...")
            break
            
    # Liberar recursos
    cap.release()
    cv2.destroyAllWindows()

if __name__ == "__main__":
    main()