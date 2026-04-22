import sys
import asyncio
import threading
import http.server
import socketserver
import webbrowser
import os
import time

# SOLUCIÓN: Forzar UTF-8 para que la consola de Windows no crashee
if sys.stdout.encoding != 'utf-8':
    sys.stdout.reconfigure(encoding='utf-8')

from serverWS import ServidorVision  
from clientUDP import ClienteUnity   
from poseAnalizer import AnalizadorPose 

unity = ClienteUnity()
analizador = AnalizadorPose(umbral_confianza=0.85)

def manejar_entrada_ia(clase, probabilidad):
    pose_limpia = analizador.procesar(clase, probabilidad)
    unity.enviar_pose(pose_limpia)
    print(f"[Python -> Unity] {pose_limpia} ({probabilidad*100:.1f}%)")

PUERTO_WEB = 8000
DIRECTORIO_WEB = "../WebVision" 
httpd = None

def iniciar_servidor_web():
    global httpd
    try:
        os.chdir(DIRECTORIO_WEB)
        Handler = http.server.SimpleHTTPRequestHandler
        
        class QuietHandler(Handler):
            def log_message(self, format, *args):
                pass 
                
        # SOLUCIÓN: Evita el error de "Puerto 8000 ya está en uso" (Zombie process)
        socketserver.TCPServer.allow_reuse_address = True
        httpd = socketserver.TCPServer(("", PUERTO_WEB), QuietHandler)
        print(f"[Web] Servidor corriendo en http://localhost:{PUERTO_WEB}")
        httpd.serve_forever()
    except Exception as e:
        print(f"[Error Web] {e}")

async def main():
    print("[Sistema] Iniciando Backend de Rehabilitacion...")

    hilo_web = threading.Thread(target=iniciar_servidor_web, daemon=True)
    hilo_web.start()

    time.sleep(1)
    url_local = f"http://localhost:{PUERTO_WEB}/index.html"
    
    # VOLVEMOS AL MÉTODO DIRECTO Y ESTABLE
    # Abrimos la web normalmente. Los permisos de cámara funcionarán sin problema.
    # El anti-lag ahora depende puramente del Web Worker en main.js
    print(f"[Sistema] Abriendo navegador en: {url_local}")
    webbrowser.open(url_local)

    servidor = ServidorVision(callback_dato_recibido=manejar_entrada_ia)
    try:
        await servidor.iniciar()
    except asyncio.CancelledError:
        pass
    finally:
        print("[Sistema] Apagando servidor WS...")

if __name__ == "__main__":
    try:
        asyncio.run(main())
    except KeyboardInterrupt:
        print("\n[Sistema] Apagado manual.")
    except Exception as e:
        print(f"\n[Sistema Error Fatal] {e}")
    finally:
        if httpd:
            httpd.shutdown()
            httpd.server_close()