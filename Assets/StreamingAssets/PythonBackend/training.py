import os
import pandas as pd
import matplotlib.pyplot as plt
import tensorflow as tf
from tensorflow.keras.applications import MobileNetV2
from tensorflow.keras import Sequential
from tensorflow.keras.layers import Dense, Dropout, GlobalAveragePooling2D
from tensorflow.keras.optimizers import Adam
from tensorflow.keras.callbacks import EarlyStopping

# --- CONFIGURACIÓN DE PARÁMETROS ---
BASE_DIR = "dataset"
TRAIN_DIR = os.path.join(BASE_DIR, "train")
VAL_DIR = os.path.join(BASE_DIR, "val")

# MobileNetV2 requiere imágenes de 224x224 píxeles para funcionar correctamente
IMG_SIZE = (224, 224)
BATCH_SIZE = 32
EPOCHS = 30  # Número máximo de iteraciones (Early Stopping podría detenerlo antes)

def cargar_datasets():
    """
    Carga y preprocesa las imágenes desde las carpetas train y val.
    Utiliza el pipeline optimizado de tf.data en lugar de los generadores antiguos.
    """
    print("🔄 Cargando y preprocesando el dataset...")
    
    # Dataset de entrenamiento
    train_ds = tf.keras.utils.image_dataset_from_directory(
        TRAIN_DIR,
        image_size=IMG_SIZE,
        batch_size=BATCH_SIZE,
        label_mode='binary',  # 0 para reposo, 1 para pose_w
        class_names=["reposo", "pose_w"],  # Forzar el orden para evitar el orden alfabético
        shuffle=True
    )
    
    # Dataset de validación (el 20% sagrado)
    val_ds = tf.keras.utils.image_dataset_from_directory(
        VAL_DIR,
        image_size=IMG_SIZE,
        batch_size=BATCH_SIZE,
        label_mode='binary',
        class_names=["reposo", "pose_w"],
        shuffle=False
    )
    
    # Preprocesamiento vital: Escalar píxeles para que coincidan con app.py
    def preprocesar_imagenes(img, label):
        return tf.keras.applications.mobilenet_v2.preprocess_input(img), label

    # Optimización de carga en memoria para evitar tirones (Prefetching)
    AUTOTUNE = tf.data.AUTOTUNE
    
    train_ds = train_ds.map(preprocesar_imagenes, num_parallel_calls=AUTOTUNE).prefetch(buffer_size=AUTOTUNE)
    val_ds = val_ds.map(preprocesar_imagenes, num_parallel_calls=AUTOTUNE).prefetch(buffer_size=AUTOTUNE)
    
    return train_ds, val_ds

def construir_modelo():
    """
    Construye la arquitectura de la Red Neuronal Convolucional (CNN)
    utilizando Transfer Learning con MobileNetV2 preentrenado con ImageNet.
    """
    print("🧠 Construyendo la red neuronal convolucional...")
    
    # 1. El Extractor: MobileNetV2 preentrenado (actúa como los 'ojos' del modelo)
    # Excluimos la capa superior original (include_top=False) para colocar nuestro clasificador personalizado
    base_model = MobileNetV2(
        weights='imagenet',
        include_top=False,
        input_shape=(224, 224, 3)
    )
    
    # Congelamos los pesos del extractor para no destruir el conocimiento preexistente de Google
    base_model.trainable = False
    
    # 2. El Clasificador personalizado para nuestro juego de ritmo
    model = Sequential([
        base_model,
        # GlobalAveragePooling2D reduce las dimensiones espaciales eficientemente (mejor que Flatten para MobileNetV2)
        GlobalAveragePooling2D(),
        # Capa densa intermedia para aprender patrones de nuestras poses particulares
        Dense(512, activation='relu'),
        # Dropout del 50% (evita que la red memorice las fotos y sufra de Overfitting)
        Dropout(0.5),
        # Capa final con activación Sigmoide para clasificación binaria (rango 0.0 a 1.0)
        Dense(1, activation='sigmoid')
    ])
    
    # Compilar el modelo con un learning rate controlado y pérdida binaria
    model.compile(
        optimizer=Adam(learning_rate=0.001),
        loss='binary_crossentropy',
        metrics=['accuracy']
    )
    
    model.summary()
    return model

def entrenar():
    train_ds, val_ds = cargar_datasets()
    model = construir_modelo()
    
    # --- PREVENCIÓN DE OVERFITTING: EARLY STOPPING ---
    # Si la pérdida de validación (val_loss) no mejora durante 4 épocas seguidas,
    # detiene el entrenamiento y restaura los mejores pesos obtenidos.
    early_stop = EarlyStopping(
        monitor='val_loss',
        patience=4,
        restore_best_weights=True,
        verbose=1
    )
    
    print("\n🚀 Iniciando entrenamiento de la red neuronal...")
    history = model.fit(
        train_ds,
        validation_data=val_ds,
        epochs=EPOCHS,
        callbacks=[early_stop]
    )
    
    # --- GUARDAR EL MODELO MAESTRO ---
    # Este archivo .keras será cargado posteriormente por nuestro servidor de inferencia UDP
    model_name = "modelo_maestro.keras"
    model.save(model_name)
    print(f"\n💾 ¡Modelo maestro guardado con éxito como '{model_name}'!")
    
    # --- EXPORTAR HISTORIAL A CSV PARA KNIME ---
    hist_df = pd.DataFrame(history.history)
    csv_name = "historial_entrenamiento.csv"
    hist_df.to_csv(csv_name, index=False)
    print(f"📊 Historial exportado a '{csv_name}' para su análisis directo en KNIME.")
    
    # --- GENERAR Y GUARDAR GRÁFICAS AUTOMÁTICAS (PYTHON) ---
    print("📈 Guardando curvas de rendimiento en formato PNG...")
    
    # Gráfica 1: Pérdida (Loss)
    plt.figure(figsize=(8, 5))
    plt.plot(history.history['loss'], label='Entrenamiento (Train Loss)', color='blue', linewidth=2)
    plt.plot(history.history['val_loss'], label='Validación (Val Loss)', color='red', linestyle='--', linewidth=2)
    plt.title('Curva de Pérdida del Modelo (Loss)')
    plt.xlabel('Época')
    plt.ylabel('Pérdida')
    plt.legend()
    plt.grid(True)
    plt.savefig('curva_perdida.png', dpi=300)
    plt.close()
    
    # Gráfica 2: Precisión (Accuracy)
    plt.figure(figsize=(8, 5))
    plt.plot(history.history['accuracy'], label='Entrenamiento (Train Acc)', color='green', linewidth=2)
    plt.plot(history.history['val_accuracy'], label='Validación (Val Acc)', color='orange', linestyle='--', linewidth=2)
    plt.title('Curva de Precisión del Modelo (Accuracy)')
    plt.xlabel('Época')
    plt.ylabel('Precisión')
    plt.legend()
    plt.grid(True)
    plt.savefig('curva_precision.png', dpi=300)
    plt.close()
    
    print("✅ Gráficas 'curva_perdida.png' y 'curva_precision.png' guardadas en la carpeta raíz.")
    print("\n--- PROCESO DE ENTRENAMIENTO COMPLETADO ---")

if __name__ == "__main__":
    entrenar()