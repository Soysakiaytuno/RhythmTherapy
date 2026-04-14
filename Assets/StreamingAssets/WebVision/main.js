// ==========================================
// main.js - EL CONTROLADOR PRINCIPAL
// ==========================================

const canvas = document.getElementById("canvas");
const statusText = document.getElementById("status");
const poseResultText = document.getElementById("pose-result");
const btnStart = document.getElementById("btn-start");

let miIA;           
let miSocket;       

async function iniciarSistema() {
    btnStart.disabled = true;
    statusText.innerText = "Iniciando: Conectando a Python y abriendo cámara...";

    miSocket = new SocketSender("ws://localhost:8765");
    miSocket.conectar();

    // RUTA CORREGIDA: Apuntamos a tu carpeta ModelAI
    const rutaModeloLocal = "./ModelAI/";
    miIA = new TMManager(rutaModeloLocal, canvas);

    const exito = await miIA.iniciarMotor();

    if (exito) {
        statusText.innerText = "¡Sistema Activo! Leyendo poses en tiempo real.";
        statusText.style.color = "#4CAF50";
        // CAMBIO 1: Reemplazamos requestAnimationFrame por setTimeout a 33ms (aprox 30 FPS)
        setTimeout(bucleDeJuego, 33);
    } else {
        statusText.innerText = "Error: No se pudo cargar la cámara o el modelo.";
        statusText.style.color = "#ff4444";
        btnStart.disabled = false;
    }
}

async function bucleDeJuego() {
    miIA.actualizarFrame();
    const prediccionActual = await miIA.obtenerPrediccion();

    if (prediccionActual) {
        let porcentaje = Math.round(prediccionActual.probabilidad * 100);
        poseResultText.innerText = `${prediccionActual.clase} (${porcentaje}%)`;

        if (prediccionActual.probabilidad > 0.85) {
            miSocket.enviarDato(prediccionActual.clase, prediccionActual.probabilidad);
        }
    }
    
    // CAMBIO 2: Volvemos a llamarlo con setTimeout en lugar de requestAnimationFrame
    setTimeout(bucleDeJuego, 33);
}