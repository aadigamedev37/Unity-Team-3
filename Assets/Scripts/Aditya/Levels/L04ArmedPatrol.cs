using UnityEngine;
using TMPro;

// One readable, local patrol. No pursuit into the bridge tutorial area.
public sealed class L04ArmedPatrol : MonoBehaviour
{
    public Transform[] waypoints;
    public Transform muzzle;
    public Transform visual;
    public StealableDrawbridge bridge;
    public AudioClip shotClip;
    public AudioClip stepClip;
    public float speed = 1.3f;
    public float sightRange = 10f;
    public float fieldOfView = 80f;
    public float warningSeconds = 2f;
    public float shotInterval = 1.2f;
    public int hitsToCatch = 3;
    public float encounterMinZ = 49f;
    public string Status { get; private set; } = "PATROL";
    public float Suspicion { get; private set; }
    private Transform player;
    private int waypoint, hits;
    private float dwell, shotTimer, lostTimer, stepTimer, flashTimer;
    private AudioSource audioSource;
    private LineRenderer tracer;
    private Light flash;
    private bool caught;
    private TMP_Text label;
    private Quaternion visualRest;

    void Start()
    {
        var body = GameObject.FindGameObjectWithTag("Player");
        if(body != null) player = body.transform;
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 1;
        audioSource.maxDistance = 18;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
        tracer = gameObject.AddComponent<LineRenderer>();
        tracer.positionCount = 2;
        tracer.startWidth = .035f; tracer.endWidth = .012f;
        tracer.material = new Material(Shader.Find("Sprites/Default"));
        tracer.startColor = Color.yellow; tracer.endColor = new Color(1,.3f,0);
        tracer.enabled = false;
        if(muzzle != null) { flash=muzzle.gameObject.AddComponent<Light>(); flash.color=new Color(1,.65f,.2f); flash.range=3; flash.intensity=0; }
        if(visual != null) visualRest=visual.localRotation;
        if(shotClip==null) {
            shotClip=AudioClip.Create("Security shot",6615,1,22050,false);
            var samples=new float[6615]; var random=new System.Random(4);
            for(int i=0;i<samples.Length;i++) samples[i]=(float)(random.NextDouble()*2-1)*Mathf.Exp(-i/650f)*.6f;
            shotClip.SetData(samples,0);
        }
        var sign = new GameObject("Guard awareness");
        sign.transform.SetParent(transform,false);
        sign.transform.localPosition = Vector3.up*2.3f;
        label=sign.AddComponent<TextMeshPro>();
        label.fontSize=2; label.alignment=TextAlignmentOptions.Center;
        label.rectTransform.sizeDelta=new Vector2(3,.6f);
    }

public bool CanSeeBody()
    {
        if(player == null || player.position.z < encounterMinZ || bridge == null || !bridge.IsBridgeReady) return false;
        var body = player.GetComponent<CharacterController>();
        Vector3 target = body != null ? body.bounds.center : player.position;
        Vector3 eye = transform.position + Vector3.up * 1.5f;
        Vector3 delta = target - eye;
        if(delta.magnitude > sightRange || Vector3.Angle(transform.forward, delta) > fieldOfView * .5f) return false;
        RaycastHit hit;
        return Physics.Raycast(eye, delta.normalized, out hit, delta.magnitude + .2f, ~0, QueryTriggerInteraction.Ignore)
            && (hit.transform == player || hit.transform.IsChildOf(player));
    }

void Update()
    {
        if(Time.timeScale==0 || caught || player==null) return;
        float dt=Time.deltaTime;
        flashTimer-=dt;
        if(tracer!=null) tracer.enabled=flashTimer>0;
        if(flash!=null) flash.intensity=flashTimer>0?3:0;
        bool sees=CanSeeBody();
        if(sees)
        {
            lostTimer=0;
            Suspicion=Mathf.Clamp01(Suspicion+dt/Mathf.Max(.2f,warningSeconds));
            Status=Suspicion<1?"DETECTED":"FIRING";
            Vector3 aim=player.position-transform.position; aim.y=0;
            if(aim.sqrMagnitude>.01f) transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(aim),160*dt);
            if(Suspicion>=1) { shotTimer-=dt; if(shotTimer<=0) { Fire(); shotTimer=shotInterval; } }
        }
        else
        {
            lostTimer+=dt; Suspicion=Mathf.Max(0,Suspicion-dt*.7f);shotTimer=.35f;
            Status=Suspicion>0?"SEARCHING":"PATROL";
            if(lostTimer>3) hits=0;
            Patrol(dt);
        }
        if(label!=null)
        {
            label.fontSize=1.1f;
            label.transform.localPosition=Vector3.up*2.05f;
            label.text=Suspicion>0?(Suspicion>=1?"!":"?"):"";
            label.color=Suspicion>=1?Color.red:Color.yellow;
            if(Camera.main!=null) label.transform.rotation=Camera.main.transform.rotation;
        }
    }

    void Patrol(float dt)
    {
        if(waypoints==null || waypoints.Length<2) return;
        if(dwell>0) { dwell-=dt; return; }
        var target=waypoints[waypoint];
        if(target==null) return;
        Vector3 delta=target.position-transform.position; delta.y=0;
        if(delta.magnitude<.15f) { waypoint=(waypoint+1)%waypoints.Length; dwell=1.5f; return; }
        transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(delta),100*dt);
        Vector3 direction=delta.normalized;
        // Stop before geometry rather than walking through it.
        if(!Physics.SphereCast(transform.position+Vector3.up*.8f,.25f,direction,out _,speed*dt+.15f,~0,QueryTriggerInteraction.Ignore))
            transform.position+=direction*Mathf.Min(speed*dt,delta.magnitude);
        if(visual!=null) visual.localRotation=visualRest*Quaternion.Euler(0,0,Mathf.Sin(Time.time*8)*2);
        stepTimer-=dt;
        if(stepTimer<=0) { if(stepClip!=null) audioSource.PlayOneShot(stepClip,.3f); stepTimer=.48f; }
    }

void Fire()
    {
        if(!CanSeeBody() || muzzle==null) return;
        Vector3 origin=muzzle.position;
        var body=player.GetComponent<CharacterController>();
        Vector3 target=body!=null?body.bounds.center:player.position;
        Vector3 direction=(target-origin).normalized;
        RaycastHit hit;
        Vector3 end=origin+direction*sightRange;
        if(Physics.Raycast(origin,direction,out hit,sightRange,~0,QueryTriggerInteraction.Ignore))
        {
            end=hit.point;
            if(hit.transform==player || hit.transform.IsChildOf(player)) hits++;
        }
        tracer.SetPosition(0,origin); tracer.SetPosition(1,end); flashTimer=.09f;
        if(shotClip!=null) audioSource.PlayOneShot(shotClip,.5f);
        if(hits>=hitsToCatch)
        {
            caught=true; Status="CAUGHT";
            if(label!=null)label.text="CAUGHT";
            Invoke(nameof(Restart),.6f);
        }
    }
    void Restart()
    {
        var restart=FindAnyObjectByType<RestartSystem>();
        if(restart!=null) restart.RestartCurrentLevel();
    }
    void OnDestroy()
    {
        if(tracer!=null && tracer.material!=null) Destroy(tracer.material);
    }
}
