import asyncio
import websockets
import json

class ServidorVision:
    def __init__(self, callback_dato_recibido):
        self.callback = callback_dato_recibido # Función a llamar cuando llegue algo

    async def escuchar(self, websocket):
        print("🔗 [Visión] Navegador conectado.")
        try:
            async for mensaje in websocket:
                datos = json.loads(mensaje)
                # Pasamos el dato al orquestador
                self.callback(datos.get("clase"), datos.get("probabilidad"))
        except websockets.exceptions.ConnectionClosed:
            print("❌ [Visión] Navegador desconectado.")

    async def iniciar(self, host="localhost", puerto=8765):
        print(f"📡 Servidor WebSockets en ws://{host}:{puerto}")
        async with websockets.serve(self.escuchar, host, puerto):
            await asyncio.Future()