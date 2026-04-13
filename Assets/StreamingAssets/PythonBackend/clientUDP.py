import socket

class ClienteUnity:
    def __init__(self, ip="127.0.0.1", puerto=5005):
        self.ip = ip
        self.puerto = puerto
        self.sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)

    def enviar_pose(self, nombre_pose):
        # Convertimos el texto a bytes y lo disparamos
        mensaje = nombre_pose.encode('utf-8')
        self.sock.sendto(mensaje, (self.ip, self.puerto))