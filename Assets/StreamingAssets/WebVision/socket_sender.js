// ==========================================
// socket_sender.js - MÓDULO DE COMUNICACIÓN
// ==========================================

class SocketSender {
    constructor(url) {
        this.url = url;
        this.socket = null;
        this.conectado = false;
    }

    conectar() {
        console.log(`[Red] Intentando conectar a ${this.url}...`);
        this.socket = new WebSocket(this.url);

        // Cuando la conexión es exitosa
        this.socket.onopen = () => {
            console.log("🟢 [Red] Conectado exitosamente al servidor de Python.");
            this.conectado = true;
        };

        // Si ocurre un error de conexión
        this.socket.onerror = (error) => {
            console.error("🔴 [Red] Error en la conexión WebSocket:", error);
            this.conectado = false;
        };

        // Cuando se cierra la conexión
        this.socket.onclose = () => {
            console.warn("🟡 [Red] Conexión cerrada. El servidor de Python podría estar apagado.");
            this.conectado = false;
        };
    }

    // Función para empaquetar y enviar el dato
    enviarDato(claseDetectada, probabilidad) {
        // Solo enviamos si realmente estamos conectados
        if (this.conectado && this.socket.readyState === WebSocket.OPEN) {
            const paquete = {
                clase: claseDetectada,
                probabilidad: probabilidad
            };
            
            // Convertimos el objeto a texto JSON y lo enviamos
            this.socket.send(JSON.stringify(paquete));
        }
    }
}