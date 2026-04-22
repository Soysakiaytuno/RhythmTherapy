using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks; 
using UnityEngine;
using RhythmHealth.Core.Input;
using RhythmHealth.Data;
using RhythmHealth.Minigames;

public class OrchestraMinigame : MinigameBase
{
    [Header("Clips de Audio (SFX)")]
    public AudioClip sfx_mech_alert;
    public AudioClip sfx_string_sustain;
    public AudioClip sfx_brass_stab;
    public AudioClip sfx_cymbal_crash;
    public AudioClip sfx_mech_zap;
    public AudioClip sfx_snare_hit; 

    [Header("Animadores de la Banda")]
    public Animator maestroAnimator;
    public Animator drumsAnimator;   // Percusión
    public Animator celloAnimator;   // Cuerdas
    public Animator brassAnimator;   // Trompetas

    private enum MaestroState { Idle, Warning, Holding, Outcome }
    private MaestroState currentState = MaestroState.Idle;
    
    private bool isFreeformHolding = false;
    
    // Variable para intercalar el redoble en cada Tick
    private bool drumRollToggle = false;

    private AudioSource alertSource;     
    private AudioSource sustainSource;   
    private AudioSource sfxSource;       

    public override List<MinigameBlockDef> GetAvailableBlocks()
    {
        return new List<MinigameBlockDef> 
        { 
            new MinigameBlockDef { blockID = "SwitchGame", displayName = "🎬 Entrar a Orquesta", hasDuration = false, demandsInput = false, forcedPose = PlayerAction.Reposo },
            new MinigameBlockDef { 
                blockID = "Action_HoldW", 
                displayName = "🎻 Acción: Pose W (Hold)", 
                hasDuration = true, 
                demandsInput = true, 
                forcedPose = PlayerAction.Pose_W,
                expectedParameters = new List<BlockParamDef> {
                    new BlockParamDef { key = "pitch", name = "Afinación Violín (Semitonos)", type = BlockParamDef.Type.Int }
                }
            }
        };
    }

    public override void OnPreLoad() 
    { 
        minigameName = "Orquesta Robot"; 
        
        transform.localPosition = Vector3.zero;
        EncuadrarCamara();
        
        if (alertSource == null)
        {
            alertSource = gameObject.AddComponent<AudioSource>(); alertSource.playOnAwake = false;
            sustainSource = gameObject.AddComponent<AudioSource>(); sustainSource.playOnAwake = false;
            sustainSource.loop = true; sustainSource.clip = sfx_string_sustain;
            sfxSource = gameObject.AddComponent<AudioSource>(); sfxSource.playOnAwake = false;
        }
    }

    private void EncuadrarCamara()
    {
        if (Camera.main != null)
        {
            Camera.main.orthographic = true;
            Camera.main.orthographicSize = cameraOrthographicSize; 
            Camera.main.transform.position = new Vector3(transform.position.x, transform.position.y, -10f);
        }
    }

    public override void OnPlayerAction(PlayerAction action)
    {
        if (currentState != MaestroState.Idle) return;

        if (action == PlayerAction.Pose_W)
        {
            isFreeformHolding = true;
            if (maestroAnimator != null) maestroAnimator.Play("PoseW_Enter");
        }
        else if (isFreeformHolding)
        {
            isFreeformHolding = false;
            if (maestroAnimator != null) maestroAnimator.Play("PoseW_Release");
        }
    }

    public override void OnBeatPulse(int beatNum)
    {
        if (currentState == MaestroState.Idle)
        {
            if (!isFreeformHolding && maestroAnimator != null) PlayBop(maestroAnimator);
            
            if (drumsAnimator != null) PlayBop(drumsAnimator);
            if (celloAnimator != null) PlayBop(celloAnimator);
            if (brassAnimator != null) PlayBop(brassAnimator);

            ForceEditorAnimationUpdate();
        }
    }

    private void PlayBop(Animator anim)
    {
        anim.Play("Idle", -1, 0f);
        anim.Update(0f); 
        anim.Play("Bop", -1, 0f);
    }

    // =========================================================
    // FASE 1: AVISO PREVIO (ANTICIPACIÓN) - 4 BEATS (3 GOLPES, 1 SILENCIO)
    // =========================================================
    public override void OnBlockBeatWarning(string blockID, int beatsLeftToHit, List<EventParameter> parameters)
    {
        if (blockID == "Action_HoldW") 
        {
            currentState = MaestroState.Warning;

            // Disparamos el golpe EXACTAMENTE cuando faltan 4, 3 y 2 beats.
            // Cuando falta 1 beat (beatsLeftToHit == 1), no entra aquí, creando el silencio dramático.
            if (beatsLeftToHit <= 4 && beatsLeftToHit >= 2) 
            {
                drumRollToggle = !drumRollToggle;
                
                // 1. Animación intercalada
                if (drumsAnimator != null) 
                {
                    string stateName = drumRollToggle ? "Warning1" : "Warning2";
                    drumsAnimator.Play(stateName, -1, 0f);
                }

                // 2. Sonido al mismo instante
                if (sfxSource != null && sfx_snare_hit != null) 
                {
                    sfxSource.PlayOneShot(sfx_snare_hit, 0.7f);
                }
            }
            else if (beatsLeftToHit == 1)
            {
                // En el último beat antes de la pose (el silencio), volvemos a Idle para dar claridad visual
                if (drumsAnimator != null) 
                {
                    drumsAnimator.Play("Idle", -1, 0f);
                }
            }
        }
    }

    // =========================================================
    // FASE 2: EL JUGADOR ENTRA EN LA POSE
    // =========================================================
    public override void OnCueHoldStart(string blockID, TimingAccuracy accuracy, List<EventParameter> parameters)
    {
        if (blockID == "Action_HoldW") 
        {
            currentState = MaestroState.Holding;
            isFreeformHolding = false; 
            
            if (maestroAnimator != null) maestroAnimator.Play("PoseW_Enter");
            
            // Ya no forzamos el Idle de la batería aquí, para que sigan tocando en el Hold
            if (celloAnimator != null) celloAnimator.Play("Hold"); 
            if (brassAnimator != null) brassAnimator.Play("Charge"); 

            alertSource.PlayOneShot(sfx_mech_alert, 0.5f);
            
            if (Application.isPlaying) StartCoroutine(FadeInAudio(sustainSource, 0f, 0.25f, GetViolinBasePitch(parameters)));
            else
            {
                sustainSource.volume = 0.25f;
                sustainSource.pitch = GetViolinBasePitch(parameters);
                sustainSource.Play();
            }
        }
    }

    // =========================================================
    // FASE 3: MANTENIENDO LA POSE (MEDIOS BEATS EXACTOS)
    // =========================================================
    public override void OnCueHoldTick(string blockID, float currentTickBeat, float beatsLeftToRelease, List<EventParameter> parameters)
    {
        if (blockID == "Action_HoldW")
        {
            if (Mathf.Abs(beatsLeftToRelease - 1.0f) < 0.05f) alertSource.PlayOneShot(sfx_mech_alert, 0.4f);

            // Esta función se ejecuta exactamente cada 0.5 beats garantizado por el RhythmEventManager.
            drumRollToggle = !drumRollToggle;

            // 1. Animación de Tambor Sincronizada
            if (drumsAnimator != null)
            {
                string stateName = drumRollToggle ? "Warning1" : "Warning2";
                drumsAnimator.Play(stateName, -1, 0f);
                
                #if UNITY_EDITOR
                if (!Application.isPlaying) drumsAnimator.Update(0f);
                #endif
            }

            // 2. Sonido de Tambor Sincronizado (Volumen dinámico)
            if (sfxSource != null && sfx_snare_hit != null)
            {
                // Acentuamos ligeramente el golpe si es un beat entero, y suave si es un medio beat
                float vol = (currentTickBeat % 1f < 0.1f) ? 0.6f : 0.4f;
                sfxSource.PlayOneShot(sfx_snare_hit, vol);
            }
        }
    }

    public override void OnCueHoldUpdate(string blockID, float progress, List<EventParameter> parameters)
    {
        if (blockID == "Action_HoldW") 
        {
            sustainSource.pitch = Mathf.Lerp(GetViolinBasePitch(parameters), GetViolinBasePitch(parameters) * 1.2f, progress);
            
            #if UNITY_EDITOR
            if(!Application.isPlaying && maestroAnimator != null && progress > 0.1f)
            {
                 var stateInfo = maestroAnimator.GetCurrentAnimatorStateInfo(0);
                 if (stateInfo.IsName("PoseW_Enter") && stateInfo.normalizedTime >= 0.9f)
                     maestroAnimator.Play("PoseW_Hold");
            }
            #endif
        }
    }

    // =========================================================
    // FASE 4: ÉXITO (RELEASE)
    // =========================================================
    public override void OnCueHoldComplete(string blockID, List<EventParameter> parameters)
    {
        if (blockID == "Action_HoldW")
        {
            sustainSource.Stop();
            sfxSource.PlayOneShot(sfx_brass_stab, 0.45f);
            sfxSource.PlayOneShot(sfx_cymbal_crash, 0.35f);
            
            TriggerBandOutcome(
                maestroAnim: "PoseW_Success",
                drumsAnim: "Hit",
                celloAnim: "Idle",
                brassAnim: "Release",
                lockDuration: 0.5f
            );
        }
    }

    // =========================================================
    // FASE 5: FALLO (MISS / DROP)
    // =========================================================
    public override void OnCueMiss(string blockID, List<EventParameter> parameters) 
    {
        ExecuteFail();
    }

    public override void OnCueHoldDrop(string blockID, List<EventParameter> parameters)
    {
        ExecuteFail();
    }

    private void ExecuteFail()
    {
        sustainSource.Stop();
        sfxSource.PlayOneShot(sfx_mech_zap, 0.4f);
        
        TriggerBandOutcome(
            maestroAnim: "Miss",
            drumsAnim: "Miss",
            celloAnim: "Miss",
            brassAnim: "Miss",
            lockDuration: 1.0f
        );
    }

    // --- FUNCIONES AUXILIARES DE ANIMACIÓN ---

    private void TriggerBandOutcome(string maestroAnim, string drumsAnim, string celloAnim, string brassAnim, float lockDuration)
    {
        currentState = MaestroState.Outcome;

        if (maestroAnimator != null) maestroAnimator.Play(maestroAnim);
        if (drumsAnimator != null) drumsAnimator.Play(drumsAnim);
        if (celloAnimator != null) celloAnimator.Play(celloAnim);
        if (brassAnimator != null) brassAnimator.Play(brassAnim);

        ForceEditorAnimationUpdate();
        
        if (Application.isPlaying) StartCoroutine(ResetToIdleAfter(lockDuration));
        else HandleEditorReset(lockDuration);
    }

    private async void HandleEditorReset(float lockDuration)
    {
        int ms = Mathf.RoundToInt(lockDuration * 1000);
        await Task.Delay(ms);
        if (this == null) return; 
        ResetState();
    }

    private IEnumerator ResetToIdleAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        ResetState();
    }

    public override void OnPreviewStart() { base.OnPreviewStart(); ResetState(); }
    public override void OnPreviewStop() { base.OnPreviewStop(); ResetState(); }

    private void ResetState()
    {
        currentState = MaestroState.Idle;
        isFreeformHolding = false;
        
        if (sustainSource != null) sustainSource.Stop();
        if (alertSource != null) alertSource.Stop();
        
        if (maestroAnimator != null) maestroAnimator.Play("Idle");
        if (drumsAnimator != null) drumsAnimator.Play("Idle");
        if (celloAnimator != null) celloAnimator.Play("Idle");
        if (brassAnimator != null) brassAnimator.Play("Idle");
        
        ForceEditorAnimationUpdate();
    }

    private float GetViolinBasePitch(List<EventParameter> parameters)
    {
        int semitonos = 0;
        if (parameters != null)
        {
            foreach(var p in parameters) { if (p.key == "pitch") semitonos = p.intValue; }
        }
        return Mathf.Pow(2f, semitonos / 12f);
    }

    private void ForceEditorAnimationUpdate()
    {
        #if UNITY_EDITOR
        if (!Application.isPlaying) 
        {
            float dt = Time.deltaTime > 0 ? Time.deltaTime : 0.016f;
            if (maestroAnimator != null) maestroAnimator.Update(dt);
            if (drumsAnimator != null) drumsAnimator.Update(dt);
            if (celloAnimator != null) celloAnimator.Update(dt);
            if (brassAnimator != null) brassAnimator.Update(dt);
        }
        #endif
    }

    #if UNITY_EDITOR
    protected override void EditorUpdateLoop(float dt)
    {
        EncuadrarCamara();

        if (maestroAnimator != null) maestroAnimator.Update(dt);
        if (drumsAnimator != null) drumsAnimator.Update(dt);
        if (celloAnimator != null) celloAnimator.Update(dt);
        if (brassAnimator != null) brassAnimator.Update(dt);
    }
    #endif

    private IEnumerator FadeInAudio(AudioSource source, float duration, float targetVolume = 1f, float targetPitch = 1f)
    {
        source.volume = 0f; 
        source.pitch = targetPitch; 
        source.Play();
        float time = 0;
        while (time < duration) { time += Time.deltaTime; source.volume = Mathf.Lerp(0f, targetVolume, time / duration); yield return null; }
        source.volume = targetVolume;
    }
}