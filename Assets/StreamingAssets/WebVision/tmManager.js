// ==========================================
// tm_manager.js - MÓDULO DE INTELIGENCIA ARTIFICIAL
// ==========================================

class TMManager {
    constructor(rutaModeloLocal, canvasElement) {
        this.rutaModeloLocal = rutaModeloLocal;
        this.canvas = canvasElement;
        this.ctx = canvasElement.getContext("2d");
        
        this.modelo = null;
        this.webcam = null;
        this.maxPredicciones = 0;
    }

    async iniciarMotor() {
        try {
            console.log("[IA] Cargando modelo local desde:", this.rutaModeloLocal);
            const modelURL = this.rutaModeloLocal + "model.json";
            const metadataURL = this.rutaModeloLocal + "metadata.json";

            // 1. Cargar el modelo a la memoria RAM
            this.modelo = await tmPose.load(modelURL, metadataURL);
            this.maxPredicciones = this.modelo.getTotalClasses();

            // 2. Configurar la cámara web
            const tamano = 400; // Resolución (ancho y alto)
            const efectoEspejo = true; 
            this.webcam = new tmPose.Webcam(tamano, tamano, efectoEspejo);
            
            // Solicitar permisos y encender cámara
            await this.webcam.setup(); 
            await this.webcam.play();
            
            console.log("🟢 [IA] Modelo cargado y cámara encendida.");
            return true; 

        } catch (error) {
            console.error("🔴 [IA] Error crítico al iniciar la IA:", error);
            return false;
        }
    }

    // Esta función debe llamarse 30 veces por segundo para "grabar" el video
    actualizarFrame() {
        if (this.webcam) {
            this.webcam.update();
        }
    }

    // Calcula la pose y devuelve la ganadora
    async obtenerPrediccion() {
        if (!this.modelo || !this.webcam) return null;

        // Extraer los puntos del cuerpo (poseNet) y predecir
        const { pose, posenetOutput } = await this.modelo.estimatePose(this.webcam.canvas);
        const predicciones = await this.modelo.predict(posenetOutput);

        // Buscar qué pose tiene el mayor porcentaje
        let mejorPose = "Reposo";
        let mayorProbabilidad = 0;

        for (let i = 0; i < this.maxPredicciones; i++) {
            if (predicciones[i].probability > mayorProbabilidad) {
                mayorProbabilidad = predicciones[i].probability;
                mejorPose = predicciones[i].className;
            }
        }

        // Dibujar en la pantalla
        this.dibujarCanvas(pose);

        return {
            clase: mejorPose,
            probabilidad: mayorProbabilidad
        };
    }

    // Función interna para dibujar el video y el esqueleto
    dibujarCanvas(pose) {
        if (this.webcam.canvas) {
            this.ctx.drawImage(this.webcam.canvas, 0, 0);
            
            // Dibujar los puntos y líneas si hay una pose detectada
            if (pose) {
                const confianzaMinima = 0.5;
                tmPose.drawKeypoints(pose.keypoints, confianzaMinima, this.ctx);
                tmPose.drawSkeleton(pose.keypoints, confianzaMinima, this.ctx);
            }
        }
    }
}