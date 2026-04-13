import asyncio
import threading
import http.server
import socketserver
import webbrowser
import os
import time

from serverWS import ServidorVision  # Adaptado a tu nombre de archivo
from clientUDP import ClienteUnity   # Adaptado a tu nombre de archivo
from poseAnalizer import AnalizadorPose # Adaptado a tu nombre de archivo

unity = ClienteUnity()
analizador = AnalizadorPose(umbral_confianza=0.85)

def manejar_entrada_ia(clase, probabilidad):
    pose_limpia = analizador.procesar(clase, probabilidad)
    unity.enviar_pose(pose_limpia)
    print(f"📤 Enviado a Unity: {pose_limpia} ({probabilidad*100:.1f}%)")

PUERTO_WEB = 8000
# RUTA CORREGIDA: Tu carpeta se llama WebVision (sin guion bajo)
DIRECTORIO_WEB = "../WebVision" 

def iniciar_servidor_web():
    try:
        os.chdir(DIRECTORIO_WEB)
        Handler = http.server.SimpleHTTPRequestHandler
        
        class QuietHandler(Handler):
            def log_message(self, format, *args):
                pass 
                
        with socketserver.TCPServer(("", PUERTO_WEB), QuietHandler) as httpd:
            print(f"🌐 [Python] Servidor Web corriendo en http://localhost:{PUERTO_WEB}")
            httpd.serve_forever()
    except FileNotFoundError:
        print(f"❌ [Error] No se encontró la carpeta {DIRECTORIO_WEB}. Revisa la estructura.")

async def main():
    print("🚀 [Python] Iniciando el Sistema de Rehabilitación...")

    hilo_web = threading.Thread(target=iniciar_servidor_web, daemon=True)
    hilo_web.start()

    time.sleep(1)
    url_local = f"http://localhost:{PUERTO_WEB}/index.html"
    print(f"🖥️ Abriendo interfaz visual en: {url_local}")
    webbrowser.open(url_local)

    servidor = ServidorVision(callback_dato_recibido=manejar_entrada_ia)
    await servidor.iniciar()

if __name__ == "__main__":
    try:
        asyncio.run(main())
    except KeyboardInterrupt:
        print("\n🛑 [Python] Sistema apagado.")