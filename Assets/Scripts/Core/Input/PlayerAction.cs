namespace RhythmHealth.Core.Input
{
    /// <summary>
    /// Define el vocabulario exacto de poses que Unity entiende desde Python.
    /// </summary>
    public enum PlayerAction
    {
        Reposo,
        Pose_W,
        Pose_T,
        Pose_Y,
        Giro_Izq,
        Giro_Der,
        Inclinacion_Izq,
        Inclinacion_Der,
        Desconocido
    }
}