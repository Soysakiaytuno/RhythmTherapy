import sys
import time
import threading
import os
import subprocess

# --- AUTO-INSTALADOR DE DEPENDENCIAS ---
def verificar_e_instalar_librerias():
    try:
        import cv2
        import numpy
        import tensorflow
    except ImportError:
        print("\n[Sistema] Detectando primera ejecucion. Instalando librerias de IA necesarias...")
        print("[Sistema] Esto puede tardar varios minutos (descargando TensorFlow). Por favor, no cierres el juego...\n")
        subprocess.check_call([sys.executable, "-m", "pip", "install", "tensorflow", "opencv-python", "numpy"])
        print("\n[Sistema] ✅ Librerias instaladas con exito!\n")

verificar_e_instalar_librerias()

import cv2
import numpy as np
import tensorflow as tf

# SOLUCIÓN: Forzar UTF-8 para que la consola de Windows no crashee
if sys.stdout.encoding != 'utf-8':
    sys.stdout.reconfigure(encoding='utf-8')

from clientUDP import ClienteUnity   
from poseAnalizer import AnalizadorPose 

def resource_path(relative_path):
    """
    Obtiene la ruta absoluta al recurso, funciona tanto en desarrollo como dentro de un .exe de PyInstaller.
    Cuando PyInstaller crea un .exe, extrae los archivos a una carpeta temporal (_MEIPASS).
    """
    try:
        # Estamos dentro de un .exe de PyInstaller
        base_path = sys._MEIPASS
    except Exception:
        # Estamos en un entorno de desarrollo normal
        base_path = os.path.abspath(".")
    return os.path.join(base_path, relative_path)

# --- PARÁMETROS DEL MODELO ---
MODEL_PATH = resource_path("modelo_maestro.keras")

# --- VARIABLES GLOBALES PARA HILO UDP ---
ultima_pose = "Reposo"
ejecutando = True
frame_actual = None
ret_actual = False

def ametralladora_udp(unity_client):
    """
    Envía la última pose detectada a Unity de forma constante a 60 FPS (cada ~16ms).
    Esto elimina el lag de red y desvincula el envío del pesado cálculo de la IA.
    """
    global ultima_pose, ejecutando
    while ejecutando:
        unity_client.enviar_pose(ultima_pose)
        time.sleep(0.016)

def capturar_camara(cap):
    """
    Hilo dedicado exclusivamente a vaciar el buffer de la cámara en tiempo real.
    Garantiza que la IA siempre lea el fotograma MÁS RECIENTE, eliminando el input lag.
    """
    global frame_actual, ret_actual, ejecutando
    while ejecutando:
        ret_actual, frame_actual = cap.read()

def main():
    global ultima_pose, ejecutando, frame_actual, ret_actual
    print("[Sistema] Iniciando Backend de IA Local con TensorFlow...")
    
    # Detectar si Unity solicitó ejecución en segundo plano (sin interfaz gráfica)
    modo_headless = "--headless" in sys.argv

    # 1. Cargar el modelo maestro entrenado
    print("[IA] Cargando modelo maestro convolucional...")
    try:
        model = tf.keras.models.load_model(MODEL_PATH)
        print("[IA] ✅ ¡Modelo cargado exitosamente!")
    except Exception as e:
        print(f"[Error Fatal] No se pudo cargar el modelo '{MODEL_PATH}': {e}")
        return

    # Inicializamos el cliente UDP apuntando al puerto que escucha Unity (5006)
    unity = ClienteUnity(ip="127.0.0.1", puerto=5006)
    # Reducimos drásticamente el umbral para reaccionar desde el inicio del movimiento
    analizador = AnalizadorPose(umbral_confianza=0.55)

    # 2. Encender la cámara web
    print("[Cámara] Inicializando cámara web...")
    # Usar CAP_DSHOW en Windows reduce drásticamente el lag de hardware de la cámara
    cap = cv2.VideoCapture(0, cv2.CAP_DSHOW)
    
    if not cap.isOpened():
        print("[Advertencia] Fallo con DirectShow, intentando método por defecto...")
        cap = cv2.VideoCapture(0)
        if not cap.isOpened():
            print("[Error Fatal] No se pudo acceder a la cámara web.")
            return

    cap.set(cv2.CAP_PROP_FRAME_WIDTH, 640)
    cap.set(cv2.CAP_PROP_FRAME_HEIGHT, 480)
    # Limitar el buffer de la cámara a 1 para evitar input lag acumulativo
    cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)

    print("\n🚀 ¡SISTEMA IA EN MARCHA!")
    print("Enviando poses a Unity en tiempo real por UDP.")

    # 3. Iniciar el hilo de la Ametralladora UDP
    hilo_udp = threading.Thread(target=ametralladora_udp, args=(unity,), daemon=True)
    hilo_udp.start()
    
    # 4. Iniciar el hilo de captura de cámara constante
    hilo_cam = threading.Thread(target=capturar_camara, args=(cap,), daemon=True)
    hilo_cam.start()
    
    if modo_headless:
        print("[Modo Headless] La ventana de video está oculta. El proceso corre en segundo plano sin pausas.")
    else:
        print("Presiona [Q] en la ventana de la cámara para salir.\n")

    prev_time = 0

    try:
        while True:
            # Esperar a que el hilo de la cámara tenga al menos un fotograma
            if not ret_actual or frame_actual is None:
                time.sleep(0.001)
                continue

            # Congelar el fotograma actual para analizarlo sin interferencias
            frame = frame_actual.copy()

            frame = cv2.flip(frame, 1)
            h, w, _ = frame.shape

            # --- PREPROCESAMIENTO ---
            img_resized = cv2.resize(frame, (224, 224))
            img_rgb = cv2.cvtColor(img_resized, cv2.COLOR_BGR2RGB)
            img_batch = np.expand_dims(img_rgb, axis=0)
            img_preprocessed = tf.keras.applications.mobilenet_v2.preprocess_input(img_batch)

            # --- INFERENCIA ---
            prediction = model(img_preprocessed, training=False)
            probabilidad_sigmoid = float(prediction[0][0])

            # Adaptar la probabilidad según la arquitectura binaria (0 es reposo, 1 es Pose_W)
            if probabilidad_sigmoid >= 0.5:
                clase_cruda = "Pose_W"
                confianza = probabilidad_sigmoid
            else:
                clase_cruda = "Reposo"
                confianza = 1.0 - probabilidad_sigmoid

            # --- FILTRO Y ACTUALIZACIÓN GLOBAL ---
            pose_limpia = analizador.procesar(clase_cruda, confianza)
            ultima_pose = pose_limpia  # El hilo secundario lo enviará automáticamente a Unity

            # --- VISUALIZACIÓN ---
            curr_time = time.time()
            fps = 1 / (curr_time - prev_time) if (curr_time - prev_time) > 0 else 0
            prev_time = curr_time

            color_barra = (0, 255, 0) if pose_limpia == "Pose_W" else (0, 0, 255)
            largo_barra = int(confianza * 200)
            
            cv2.rectangle(frame, (20, h - 50), (220, h - 30), (50, 50, 50), -1)
            cv2.rectangle(frame, (20, h - 50), (20 + largo_barra, h - 30), color_barra, -1)
            
            cv2.putText(frame, f"POSE: {pose_limpia.upper()} ({confianza*100:.1f}%)", (20, h - 65),
                        cv2.FONT_HERSHEY_SIMPLEX, 0.6, color_barra, 2)
            cv2.putText(frame, f"FPS IA: {int(fps)}", (20, 40),
                        cv2.FONT_HERSHEY_SIMPLEX, 0.7, (255, 255, 255), 2)
            
            # Si no estamos en modo headless, mostramos la ventana y escuchamos teclado
            if not modo_headless:
                cv2.imshow("Servidor IA - Juego de Ritmo", frame)
                if cv2.waitKey(1) & 0xFF == ord('q'):
                    break
            else:
                # YIELD VITAL: Reducido a 2ms. Permite a Windows respirar pero reacciona
                # muchísimo más rápido al procesar la IA.
                time.sleep(0.002)
                
    except KeyboardInterrupt:
        print("\n[Sistema] Apagado manual por teclado.")
    finally:
        ejecutando = False  # Apagamos el hilo UDP
        print("[Sistema] Apagando y liberando cámara...")
        cap.release()
        cv2.destroyAllWindows()

if __name__ == "__main__":
    main()