import socket
import time

sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
ip = "127.0.0.1"
puerto = 5005

print(f"🚀 Iniciando metralleta UDP hacia {ip}:{puerto}...")
print("Abre Unity y dale a Play. Deberías ver texto amarillo.")

try:
    while True:
        mensaje = "Pose_W"
        sock.sendto(mensaje.encode('utf-8'), (ip, puerto))
        print(f"Disparo enviado: {mensaje}")
        time.sleep(1) # Dispara 1 vez por segundo
except KeyboardInterrupt:
    print("\nMetralleta detenida.")