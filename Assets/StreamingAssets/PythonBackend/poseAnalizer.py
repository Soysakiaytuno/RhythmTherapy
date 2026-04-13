class AnalizadorPose:
    def __init__(self, umbral_confianza=0.85):
        self.umbral = umbral_confianza
        self.ultima_pose_valida = "Reposo"

    def procesar(self, nombre_pose, confianza):
        # Filtro básico: Si la IA no está segura, mantenemos la pose anterior
        if confianza >= self.umbral:
            self.ultima_pose_valida = nombre_pose
            return nombre_pose
        return self.ultima_pose_valida