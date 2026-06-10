import cv2
import numpy as np
import tensorflow as tf
import socket
import time

# --- CONFIGURACIÓN DE RED (UDP) ---
# Dirección IP local y Puerto (Deben coincidir con la configuración de Unity)
UDP_IP = "127.0.0.1"
UDP_PORT = 5005

# --- PARÁMETROS DEL MODELO ---
MODEL_PATH = "modelo_maestro.keras"
UMBRAL_ACTIVACION = 0.8  # Si la predicción es >= 0.8, se considera Pose W activa

def inicializar_conexion_udp():
    """
    Crea e inicializa el socket UDP para enviar datos de forma asíncrona y veloz.
    """
    print(f"📡 Inicializando conexión UDP hacia {UDP_IP}:{UDP_PORT}...")
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    return sock

def main():
    # 1. Cargar el modelo maestro entrenado
    print("🧠 Cargando modelo maestro convolucional...")
    try:
        model = tf.keras.models.load_model(MODEL_PATH)
        print("✅ ¡Modelo cargado exitosamente!")
    except Exception as e:
        print(f"❌ Error al cargar el modelo '{MODEL_PATH}': {e}")
        print("Asegúrate de que el archivo .keras esté en la misma carpeta que este script.")
        return

    # 2. Inicializar UDP
    sock = inicializar_conexion_udp()

    # 3. Encender la cámara web
    print("📷 Inicializando cámara web...")
    cap = cv2.VideoCapture(0)
    
    if not cap.isOpened():
        print("❌ Error: No se pudo acceder a la cámara web.")
        return

    # Forzar una resolución estándar para rendimiento estable
    cap.set(cv2.CAP_PROP_FRAME_WIDTH, 640)
    cap.set(cv2.CAP_PROP_FRAME_HEIGHT, 480)

    print("\n🚀 ¡SERVIDOR DE INFERENCIA EN MARCHA!")
    print("Envía datos en tiempo real a tu juego de ritmo.")
    print("Presiona [Q] para apagar el servidor.\n")

    # Variables para calcular los FPS reales del sistema de IA
    prev_time = 0
    fps = 0

    while True:
        ret, frame = cap.read()
        if not ret:
            print("❌ Error al recibir fotograma de la cámara.")
            break

        # Espejar la cámara para que coincida con el movimiento del jugador
        frame = cv2.flip(frame, 1)
        h, w, _ = frame.shape

        # --- PREPROCESAMIENTO DE IMAGEN (Mismo pipeline de entrenamiento) ---
        # 1. Redimensionar a 224x224 (Requerido por MobileNetV2)
        img_resized = cv2.resize(frame, (224, 224))
        
        # 2. Convertir de BGR (OpenCV) a RGB (TensorFlow/MobileNetV2)
        img_rgb = cv2.cvtColor(img_resized, cv2.COLOR_BGR2RGB)
        
        # 3. Expandir dimensiones para simular un lote (Batch size de 1) -> Shape: (1, 224, 224, 3)
        img_batch = np.expand_dims(img_rgb, axis=0)
        
        # 4. Escalar y preprocesar los píxeles según los requisitos de MobileNetV2
        img_preprocessed = tf.keras.applications.mobilenet_v2.preprocess_input(img_batch)

        # --- INFERENCIA ---
        # Realizamos la predicción de forma silenciosa para no saturar la consola
        prediction = model(img_preprocessed, training=False)
        probabilidad = float(prediction[0][0])

        # --- EVALUACIÓN Y ENVÍO UDP ---
        # Determinamos la pose basándonos en el umbral calibrado
        pose_actual = "PoseW" if probabilidad >= UMBRAL_ACTIVACION else "Reposo"
        
        # Enviar el mensaje por el socket UDP (se codifica a bytes)
        mensaje = f"{pose_actual},{probabilidad:.4f}"
        sock.sendto(mensaje.encode('utf-8'), (UDP_IP, UDP_PORT))

        # --- VISUALIZACIÓN EN PANTALLA ---
        # Calcular FPS de procesamiento
        curr_time = time.time()
        fps = 1 / (curr_time - prev_time) if (curr_time - prev_time) > 0 else 0
        prev_time = curr_time

        # Dibujar una barra de progreso visual de la confianza (Sigmoide)
        # 0.0 será barra vacía, 1.0 será barra llena (color verde si pasa el umbral, rojo si no)
        color_barra = (0, 255, 0) if pose_actual == "PoseW" else (0, 0, 255)
        largo_barra = int(probabilidad * 200)
        
        # Fondo de la barra
        cv2.rectangle(frame, (20, h - 50), (220, h - 30), (50, 50, 50), -1)
        # Progreso de la barra
        cv2.rectangle(frame, (20, h - 50), (20 + largo_barra, h - 30), color_barra, -1)
        
        # Texto del estado actual y FPS
        cv2.putText(frame, f"POSE: {pose_actual.upper()} ({probabilidad*100:.1f}%)", (20, h - 65),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.6, color_barra, 2)
        cv2.putText(frame, f"FPS de IA: {int(fps)}", (20, 40),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.7, (255, 255, 255), 2)
        
        # Mostrar ventana interactiva
        cv2.imshow("Servidor de Inferencia UDP - Juego de Ritmo", frame)

        # Escuchar teclado (Cierra con la tecla Q)
        if cv2.waitKey(1) & 0xFF == ord('q'):
            break

    # Liberar recursos y cerrar conexiones
    print("\n🔌 Apagando servidor UDP...")
    cap.release()
    cv2.destroyAllWindows()
    sock.close()
    print("👋 Servidor apagado correctamente.")

if __name__ == "__main__":
    main()