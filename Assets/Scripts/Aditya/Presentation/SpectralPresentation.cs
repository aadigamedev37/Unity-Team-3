using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using StealMan.Combat;

/// <summary>Scene-owned presentation. Bounded reusable ribbons; no timeScale ownership.</summary>
[DefaultExecutionOrder(20000)]
public sealed class SpectralPresentation : MonoBehaviour
{
    public static SpectralPresentation Instance { get; private set; }
    void Awake() { Instance = this; }
    Camera cam;
    PlayerWeapon weapon;
    InputSystem input;
    StealInteractor interactor;
    Transform body, shadow;
    CharacterController motor;
    Volume volume;
    VolumeProfile profile;
    ColorAdjustments grade;
    ChromaticAberration chroma;
    Vignette vignette;
    Material energy;
    LineRenderer tether;
    readonly LineRenderer[] ribbons = new LineRenderer[32];
    readonly Vector3[] origins = new Vector3[32], directions = new Vector3[32];
    readonly float[] births = new float[32];
    int cursor;
    bool detached, applied;
    Vector3 basePosition, recoil, recoilSpeed;
    Quaternion baseRotation;
    float spectral, shift, hurt, kill, fov = 62, phase;
    Vector3 pullTarget;
    float pullUntil;
    AudioSource audioSource;
    AudioClip shiftClip;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
        Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }
    static void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (!scene.name.Contains("_Integration")) return;
        if (FindAnyObjectByType<SpectralPresentation>() == null)
            new GameObject("Spectral Presentation").AddComponent<SpectralPresentation>();
    }
    void Start()
    {
        cam = Camera.main;
        weapon = FindAnyObjectByType<PlayerWeapon>(FindObjectsInactive.Include);
        input = FindAnyObjectByType<InputSystem>();
        interactor = FindAnyObjectByType<StealInteractor>();
        var health = FindAnyObjectByType<PlayerHealth>();
        body = health != null ? health.transform : GameObject.FindGameObjectWithTag("Player")?.transform;
        shadow = interactor != null ? interactor.GetShadowTransform() : null;
        motor = body != null ? body.GetComponent<CharacterController>() : null;
        energy = new Material(Shader.Find("Sprites/Default"));
        energy.name = "Spectral HDR Energy (Runtime)";
        tether = MakeLine("Body tether", 20, .012f);
        for (int i=0;i<ribbons.Length;i++) { ribbons[i]=MakeLine("Energy ribbon "+i,4,.028f); births[i]=-100; }
        volume = gameObject.AddComponent<Volume>(); volume.isGlobal=true; volume.priority=80;
        profile = ScriptableObject.CreateInstance<VolumeProfile>(); volume.sharedProfile=profile;
        var tone=profile.Add<Tonemapping>(); tone.mode.Override(TonemappingMode.ACES);
        var bloom=profile.Add<Bloom>(); bloom.intensity.Override(.55f); bloom.threshold.Override(1.15f);
        bloom.scatter.Override(.55f); bloom.highQualityFiltering.Override(false);
        grade=profile.Add<ColorAdjustments>(); grade.postExposure.Override(-.05f); grade.contrast.Override(12);
        chroma=profile.Add<ChromaticAberration>(); chroma.intensity.Override(0);
        vignette=profile.Add<Vignette>(); vignette.intensity.Override(.22f); vignette.smoothness.Override(.65f);
        if(cam != null) { cam.allowHDR=true; cam.GetUniversalAdditionalCameraData().renderPostProcessing=true; }
        audioSource=gameObject.AddComponent<AudioSource>(); audioSource.spatialBlend=0;
        shiftClip=AudioClip.Create("Spectral bass sweep",12000,1,24000,false);
        var samples=new float[12000]; var random=new System.Random(11);
        for(int i=0;i<samples.Length;i++){float t=i/24000f; samples[i]=(Mathf.Sin(2*Mathf.PI*(105*t-65*t*t))*.7f+(float)(random.NextDouble()-.5)*.18f)*Mathf.Sin(Mathf.PI*i/samples.Length)*Mathf.Exp(-t*4);}
        shiftClip.SetData(samples,0);
        PlayerWeapon.OnWeaponFired+=Shot;
        PlayerWeapon.OnTargetHit+=Hit;
        PlayerHealth.OnPlayerDamaged+=Hurt;
        if(interactor!=null) interactor.OnStealExecuted+=Steal;
    }
    LineRenderer MakeLine(string label,int count,float width)
    {
        var go=new GameObject(label); go.transform.SetParent(transform,false);
        var line=go.AddComponent<LineRenderer>(); line.sharedMaterial=energy;
        line.positionCount=count; line.widthMultiplier=width; line.useWorldSpace=true;
        line.numCapVertices=2; line.shadowCastingMode=ShadowCastingMode.Off;
        line.receiveShadows=false; line.enabled=false; return line;
    }
    void Update()
    {
        // Remove last frame's additive camera offset before Cinemachine evaluates.
        if(applied && cam!=null){cam.transform.SetPositionAndRotation(basePosition,baseRotation);applied=false;}
        if (interactor != null && (shadow == null || !shadow.gameObject.activeInHierarchy)) shadow=interactor.GetShadowTransform();
        if(shadow!=null && shadow.GetComponent<SpectralSilhouette>()==null)shadow.gameObject.AddComponent<SpectralSilhouette>();
        bool next=input!=null && input.ActiveTarget==InputTarget.Shadow;
        if(next!=detached)
        {
            detached=next; shift=.35f;
            if(body!=null) Burst(body.position+Vector3.up*.8f,24);
            audioSource.PlayOneShot(shiftClip,.65f);
        }
    }
    void Shot(){ recoilSpeed+=new Vector3(-22,Random.Range(-4f,4f),Random.Range(-2f,2f)); }
    void Hit(bool fatal){ if(fatal)kill=.16f; }
    void Hurt(DamageInfo info)
    {
        hurt=.45f;
        float side=cam!=null?Vector3.Dot(cam.transform.right,info.ImpactDirection):1;
        recoilSpeed+=new Vector3(-15,side*14,-side*16);
    }
    void Steal(StealableBase target)
    {
        if(target==null||shadow==null)return;
        pullTarget=shadow.position+Vector3.up*.3f; pullUntil=Time.unscaledTime+.55f;
        var renderer=target.GetComponentInChildren<Renderer>();
        Burst(renderer!=null?renderer.bounds.center:target.transform.position,28);
        shift=.2f; recoilSpeed+=new Vector3(-9,3,0);
        audioSource.PlayOneShot(shiftClip,.85f);
    }
    void Burst(Vector3 origin,int count)
    {
        for(int j=0;j<count;j++){
            int i=cursor++%ribbons.Length;
            births[i]=Time.unscaledTime;origins[i]=origin;
            directions[i]=Random.onUnitSphere;directions[i].y*=.65f;
        }
    }
    void LateUpdate()
    {
        if(cam==null)return;
        bool paused=Time.timeScale<=0 || (StealMan.Core.GameManager.Instance!=null && StealMan.Core.GameManager.Instance.IsPaused);
        float dt=paused?0:Mathf.Min(Time.unscaledDeltaTime,.04f);
        shift=Mathf.Max(0,shift-dt);hurt=Mathf.Max(0,hurt-dt);kill=Mathf.Max(0,kill-dt);
        spectral=Mathf.MoveTowards(spectral,detached?1:0,dt*4);
        // Partial desaturation preserves warning hues; emissive cyan remains readable.
        grade.saturation.Override(-55*spectral);
        grade.contrast.Override(8+10*spectral);
        chroma.intensity.Override(Mathf.Clamp01(shift*.65f+hurt*.3f));
        vignette.color.Override(Color.Lerp(Color.black,new Color(.45f,.005f,.018f),hurt*2));
        vignette.intensity.Override(.22f+spectral*.08f+hurt*.45f);
        float speed=motor!=null && motor.enabled?new Vector2(motor.velocity.x,motor.velocity.z).magnitude:0;
        bool aiming=weapon!=null&&weapon.enabled&&weapon.IsAiming&&!detached;
        float target=aiming?44:speed>4.8f&&!detached?70:62;
        if(FocusAbilityController.Instance!=null&&FocusAbilityController.Instance.IsFocusActive)target-=4;
        fov=Mathf.Lerp(fov,target,1-Mathf.Exp(-dt*12));
        cam.fieldOfView=fov+kill*12+Mathf.Sin(shift/.35f*Mathf.PI)*3;
        recoilSpeed+=(-190*recoil-24*recoilSpeed)*dt; recoil+=recoilSpeed*dt;
        phase+=dt*speed*2.2f;
        basePosition=cam.transform.position;baseRotation=cam.transform.rotation;applied=true;
        float bob=!detached?Mathf.Min(speed/5,1)*.016f:0;
        Vector3 offset=new Vector3(Mathf.Sin(phase)*bob,Mathf.Abs(Mathf.Cos(phase))*bob,0);
        // Small additive dive preserves the existing collision-aware follow camera.
        offset.y-=Mathf.Sin(shift/.35f*Mathf.PI)*.12f;
        cam.transform.position+=baseRotation*offset;
        cam.transform.rotation=baseRotation*Quaternion.Euler(recoil+new Vector3(aiming?Mathf.Sin(Time.time*1.7f)*.08f:0,0,0));
        tether.enabled=detached&&body!=null&&shadow!=null;
        if(tether.enabled){
            Vector3 a=body.position+Vector3.up*.7f,b=shadow.position+Vector3.up*.18f;
            float norm=ShadowWalkAbility.Instance!=null?ShadowWalkAbility.Instance.NormalizedLeashDistance:0f;
            bool warn=norm>=0.78f;
            float tWarn=warn?Mathf.InverseLerp(0.78f,1f,norm):0f;
            float pulse=warn?0.85f+0.25f*Mathf.Sin(Time.unscaledTime*18f):1f;
            tether.widthMultiplier=Mathf.Lerp(0.012f,0.024f,tWarn);
            for(int j=0;j<20;j++){float t=j/19f; tether.SetPosition(j,Vector3.Lerp(a,b,t)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*.25f+Mathf.Sin(t*18-Time.time*4)*.025f));}
            tether.startColor=Color.Lerp(new Color(0,2.4f,3.5f,.65f),new Color(3.8f,1.35f,2.2f,.92f)*pulse,tWarn);
            tether.endColor=Color.Lerp(new Color(0,3,4,.25f),new Color(3.4f,0.85f,2.5f,.62f)*pulse,tWarn);
        }
        for(int i=0;i<ribbons.Length;i++){
            float age=Time.unscaledTime-births[i],t=age/.55f;
            var line=ribbons[i];line.enabled=t>=0&&t<1;
            if(!line.enabled)continue;
            bool pull=Time.unscaledTime<pullUntil;
            for(int j=0;j<4;j++){
                float s=Mathf.Clamp01(t-j*.035f);
                Vector3 p=pull?Vector3.Lerp(origins[i]+directions[i]*Mathf.Sin(s*Mathf.PI)*.6f,pullTarget,s*s):origins[i]+directions[i]*(s*2.3f)+Vector3.up*s*.25f;
                line.SetPosition(j,p);
            }
            line.startColor=new Color(.05f,3.5f,5f,1-t);line.endColor=new Color(0,1.5f,3,0);
            line.widthMultiplier=.035f*(1-t);
        }
    }
    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        PlayerWeapon.OnWeaponFired-=Shot;PlayerWeapon.OnTargetHit-=Hit;PlayerHealth.OnPlayerDamaged-=Hurt;
        if(interactor!=null)interactor.OnStealExecuted-=Steal;
        if(applied&&cam!=null)cam.transform.SetPositionAndRotation(basePosition,baseRotation);
        if(profile!=null)Destroy(profile);if(energy!=null)Destroy(energy);if(shiftClip!=null)Destroy(shiftClip);
    }
}
