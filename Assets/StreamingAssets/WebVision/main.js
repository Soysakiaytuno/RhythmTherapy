// ==========================================
// main.js - EL CONTROLADOR PRINCIPAL
// BUCLE HÍBRIDO AMETRALLADORA (MÁXIMA RESPUESTA EN SEGUNDO PLANO)
// ==========================================

const canvas = document.getElementById("canvas");
const statusText = document.getElementById("status");
const poseResultText = document.getElementById("pose-result");
const btnStart = document.getElementById("btn-start");

let miIA;           
let miSocket;       
let clockWorker; 

// Variable para rastrear cambios de pose y evitar pérdidas
let ultimaPoseEnviada = "";
let isPredicting = false; // Candado para evitar atascos de RAM

async function iniciarSistema() {
    btnStart.disabled = true;
    statusText.innerText = "Iniciando: Conectando a Python y abriendo cámara...";

    miSocket = new SocketSender("ws://localhost:8765");
    miSocket.conectar();

    const rutaModeloLocal = "./ModelAI/";
    miIA = new TMManager(rutaModeloLocal, canvas);

    const exito = await miIA.iniciarMotor();

    if (exito) {
        statusText.innerText = "¡Sistema Activo! Leyendo poses en tiempo real a 30 FPS.";
        statusText.style.color = "#4CAF50";
        
        activarAudioSilencioso();

        // ========================================================
        // EL REGRESO DE LA AMETRALLADORA SEGURA
        // Dispara a ciegas 30 veces por segundo (cada 33ms).
        // Obliga al navegador a mantener el ritmo sin esperar confirmaciones.
        // ========================================================
        const workerCode = `
            let timerId = null;
            self.onmessage = function(e) {
                if (e.data === 'start') {
                    // 33ms = 30 FPS exactos. 
                    timerId = setInterval(() => self.postMessage('tick'), 33);
                } else if (e.data === 'stop') {
                    clearInterval(timerId);
                }
            };
        `;
        const blob = new Blob([workerCode], {type: 'application/javascript'});
        clockWorker = new Worker(URL.createObjectURL(blob));

        // Cada vez que dispara la ametralladora, intentamos leer la cámara
        clockWorker.onmessage = () => buclePrincipal();
        
        clockWorker.postMessage('start');

    } else {
        statusText.innerText = "Error: No se pudo cargar la cámara o el modelo.";
        statusText.style.color = "#ff4444";
        btnStart.disabled = false;
    }
}

function activarAudioSilencioso() {
    try {
        const audioCtx = new (window.AudioContext || window.webkitAudioContext)();
        const oscillator = audioCtx.createOscillator();
        const gainNode = audioCtx.createGain();
        gainNode.gain.value = 0; 
        oscillator.connect(gainNode);
        gainNode.connect(audioCtx.destination);
        oscillator.start();
        console.log("Hack Anti-Throttling de Audio activado.");
    } catch(e) {
        console.warn("No se pudo iniciar el audio silencioso:", e);
    }
}

async function buclePrincipal() {
    // Si la IA aún está analizando la foto anterior, soltamos (dropeamos) este frame.
    // Esto es vital para que la ametralladora no colapse la memoria.
    if (isPredicting) return;
    
    isPredicting = true;

    try {
        miIA.actualizarFrame(); 
        const prediccionActual = await miIA.obtenerPrediccion();

        if (prediccionActual) {
            let porcentaje = Math.round(prediccionActual.probabilidad * 100);
            const UMBRAL_CONFIANZA = 0.75;
            
            let claseFinal = "Reposo";
            let probFinal = 1.0;

            if (prediccionActual.probabilidad >= UMBRAL_CONFIANZA) {
                claseFinal = prediccionActual.clase;
                probFinal = prediccionActual.probabilidad;
            }

            // BYPASS DEL DOM: Si está minimizada, no tocamos la interfaz gráfica
            if (!document.hidden) {
                poseResultText.innerText = claseFinal === "Reposo" ? `Transición: Forzando Reposo (${porcentaje}%)` : `${claseFinal} (${porcentaje}%)`;
                poseResultText.style.color = claseFinal === "Reposo" ? "#FFA500" : "#4CAF50"; 
            }

            // RÁFAGA ANTI-PÉRDIDAS UDP
            if (claseFinal !== ultimaPoseEnviada) {
                miSocket.enviarDato(claseFinal, probFinal);
                setTimeout(() => miSocket.enviarDato(claseFinal, probFinal), 10);
                setTimeout(() => miSocket.enviarDato(claseFinal, probFinal), 20);
                
                ultimaPoseEnviada = claseFinal;
                console.log(`Cambiando a: ${claseFinal} (Ráfaga enviada)`);
            } else {
                miSocket.enviarDato(claseFinal, probFinal);
            }
        }
    } catch (error) {
        console.error("Error en bucle de IA:", error);
    } finally {
        isPredicting = false; // Abrimos el candado rápidamente para el siguiente disparo
    }
}