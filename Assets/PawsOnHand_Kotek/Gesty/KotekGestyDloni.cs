using Mediapipe.Unity;
using Mediapipe.Unity.Sample;
using UnityEngine;

[DefaultExecutionOrder(-20)]
[DisallowMultipleComponent]
[RequireComponent(typeof(BunnyHandTracking))]
public sealed class KotekGestyDloni : MonoBehaviour
{
    [SerializeField] private Material materialDymku;
    [SerializeField, Min(.1f)] private float predkoscSkoku = 1.8f;
    [SerializeField, Min(.1f)] private float drogaSkoku = .35f;
    [SerializeField, Min(.2f)] private float przerwaMiedzySkokami = 1.8f;
    [SerializeField] private float czuloscObrotu = 240f;
    private BunnyHandTracking sledzenie;
    private KotekAnimacje kotek;
    private ParticleSystem dymek;
    private readonly Vector3[] punkty = new Vector3[21];
    private readonly Vector3[] drugaDlon = new Vector3[21];
    private readonly KotekRozpoznawanieGestow detektor = new KotekRozpoznawanieGestow();
    private readonly KotekRozpoznawanieGlaskania glaskanie = new KotekRozpoznawanieGlaskania();
    private long ostatniaSekwencja = -1;
    private long ostatniStrumien = -1;
    private float ostatniWynik;
    private Vector2 poprzedniWskazujacy;
    private bool maPoprzedniWskazujacy;
    public int LiczbaSkokow { get; private set; }
    public int LiczbaDymkow { get; private set; }
    public int LiczbaPowrotow { get; private set; }
    public int LiczbaGlaskan { get; private set; }
    public bool DrugaDlonNadKotkiem => glaskanie.NadKotkiem;
    public bool Zamknieta => detektor.Zamknieta;
    public KotekRozpoznawanieGestow Detektor => detektor;
    public ParticleSystem Dymek => dymek;

    private void Awake()
    {
        sledzenie = GetComponent<BunnyHandTracking>();
        kotek = sledzenie.Visual.GetComponentInChildren<KotekAnimacje>(true);
        if (kotek == null) { Debug.LogError("Brak kotka przy obiekcie śledzącym dłoń.", this); enabled = false; return; }
        PrzygotujDymek();
    }

    private void Update()
    {
        if (!sledzenie.Runner.TryGetLatestHandSnapshot(out var klatka) || klatka.AgeSeconds > .3)
        {
            detektor.UtrataDloni();
            glaskanie.UtrataKontaktu();
            maPoprzedniWskazujacy = false;
            return;
        }
        if (klatka.Sequence == ostatniaSekwencja)
        {
            if (Time.unscaledTime - ostatniWynik > .3f)
            {
                detektor.UtrataDloni();
                glaskanie.UtrataKontaktu();
                maPoprzedniWskazujacy = false;
            }
            return;
        }
        ostatniaSekwencja = klatka.Sequence;
        ostatniWynik = Time.unscaledTime;
        if (klatka.StreamId != ostatniStrumien)
        {
            ostatniStrumien = klatka.StreamId;
            detektor.Reset();
            glaskanie.Reset();
            maPoprzedniWskazujacy = false;
            sledzenie.SetHiddenByGesture(false);
            kotek.Odpoczywaj();
        }
        if (!klatka.HasHand || klatka.LandmarkCount < 21)
        {
            detektor.UtrataDloni();
            glaskanie.UtrataKontaktu();
            maPoprzedniWskazujacy = false;
            return;
        }
        for (int i = 0; i < 21; i++) punkty[i] = klatka[i];
        var zrodlo = ImageSourceProvider.ImageSource;
        float proporcje = zrodlo == null || zrodlo.textureHeight == 0 ? 1f : (float)zrodlo.textureWidth / zrodlo.textureHeight;
#if UNITY_EDITOR
        if (EditorHandRecording.Enabled) proporcje = EditorHandRecording.SourceAspectRatio;
#endif
        var reakcja = detektor.Przetworz(punkty, klatka.PalmCenter, proporcje,
            klatka.TimestampMilliseconds / 1000.0, predkoscSkoku, drogaSkoku, przerwaMiedzySkokami);
        switch (reakcja)
        {
            case KotekRozpoznawanieGestow.Reakcja.Skok:
                if (kotek.isActiveAndEnabled && !kotek.CzyGlaskany && !kotek.CzySkacze) { kotek.Skocz(); LiczbaSkokow++; }
                break;
            case KotekRozpoznawanieGestow.Reakcja.Zamkniecie:
                if (sledzenie.Visual.activeInHierarchy) PokazDymek();
                sledzenie.SetHiddenByGesture(true);
                break;
            case KotekRozpoznawanieGestow.Reakcja.Otwarcie:
                sledzenie.SetHiddenByGesture(false);
                LiczbaPowrotow++;
                break;
        }
        if (klatka.HasSecondHand)
        {
            for (int i = 0; i < 21; i++) drugaDlon[i] = klatka.GetSecondLandmark(i);
            bool mozna = !detektor.Zamknieta && kotek.isActiveAndEnabled && !kotek.CzySkacze && !kotek.CzyGlaskany;
            Rect obszar = KotekWspolrzedneObrazu.ObszarKotka(sledzenie, kotek);
            bool poglaskano = glaskanie.Przetworz(punkty, drugaDlon, obszar, proporcje, klatka.TimestampMilliseconds / 1000.0, mozna)
                && kotek.Poglaszcz();
            if (poglaskano) LiczbaGlaskan++;

            if (mozna && !poglaskano && sledzenie.Visual.activeInHierarchy && WskazujacyWystawionyResztaZgiete(drugaDlon, proporcje))
            {
                Vector2 aktualny = new Vector2(drugaDlon[8].x * proporcje, drugaDlon[8].y);
                if (maPoprzedniWskazujacy)
                {
                    float deltaX = aktualny.x - poprzedniWskazujacy.x;
                    kotek.transform.Rotate(0f, -deltaX * czuloscObrotu, 0f, Space.Self);
                }
                poprzedniWskazujacy = aktualny;
                maPoprzedniWskazujacy = true;
            }
            else maPoprzedniWskazujacy = false;
        }
        else
        {
            glaskanie.UtrataKontaktu();
            maPoprzedniWskazujacy = false;
        }
    }

    private static bool WskazujacyWystawionyResztaZgiete(Vector3[] dlon, float proporcje)
    {
        Vector3 nadgarstek = Skala(dlon[0], proporcje);
        bool wskazujacyProsty = CzyProsty(nadgarstek, dlon, 5, proporcje);
        bool resztaZgiete = CzyZgiete(nadgarstek, dlon, 9, proporcje)
            && CzyZgiete(nadgarstek, dlon, 13, proporcje)
            && CzyZgiete(nadgarstek, dlon, 17, proporcje);
        return wskazujacyProsty && resztaZgiete;
    }

    private static bool CzyProsty(Vector3 nadgarstek, Vector3[] dlon, int mcp, float proporcje)
    {
        Vector3 baza = Skala(dlon[mcp], proporcje);
        Vector3 staw = Skala(dlon[mcp + 1], proporcje);
        Vector3 czubek = Skala(dlon[mcp + 3], proporcje);
        float kierunek = Vector3.Dot((staw - baza).normalized, (czubek - staw).normalized);
        float zasieg = Vector3.Distance(nadgarstek, czubek) / Mathf.Max(.0001f, Vector3.Distance(nadgarstek, staw));
        return kierunek > .55f && zasieg > 1.12f;
    }

    private static bool CzyZgiete(Vector3 nadgarstek, Vector3[] dlon, int mcp, float proporcje)
    {
        Vector3 baza = Skala(dlon[mcp], proporcje);
        Vector3 staw = Skala(dlon[mcp + 1], proporcje);
        Vector3 czubek = Skala(dlon[mcp + 3], proporcje);
        float kierunek = Vector3.Dot((staw - baza).normalized, (czubek - staw).normalized);
        float zasieg = Vector3.Distance(nadgarstek, czubek) / Mathf.Max(.0001f, Vector3.Distance(nadgarstek, staw));
        return kierunek < .35f || zasieg < 1.02f;
    }

    private static Vector3 Skala(Vector3 p, float proporcje) => new Vector3(p.x * proporcje, p.y, p.z * proporcje);

    private void PrzygotujDymek()
    {
        GameObject obiekt = new GameObject("Dymek po zniknieciu kotka");
        obiekt.transform.SetParent(transform, false);
        dymek = obiekt.AddComponent<ParticleSystem>();
        dymek.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = dymek.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.65f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.04f, .16f);
        main.startSize = new ParticleSystem.MinMaxCurve(.065f, .14f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
        main.startColor = Color.white;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 80;
        var emission = dymek.emission;
        emission.enabled = false;
        var shape = dymek.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .055f;
        var velocity = dymek.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.y = .10f;
        var size = dymek.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .4f, 1, 1.7f));
        var color = dymek.colorOverLifetime;
        color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(new Color(.92f, .94f, .97f), 0), new GradientColorKey(new Color(.68f, .73f, .80f), 1) },
            new[] { new GradientAlphaKey(.85f, 0), new GradientAlphaKey(.65f, .3f), new GradientAlphaKey(0, 1) });
        color.color = gradient;
        dymek.GetComponent<ParticleSystemRenderer>().sharedMaterial = materialDymku;
    }

    private void PokazDymek()
    {
        var renderery = sledzenie.Visual.GetComponentsInChildren<Renderer>();
        Bounds granice = new Bounds(sledzenie.Visual.transform.position, Vector3.zero);
        var cien = GetComponent<KotekCienDloni>();
        bool pierwsza = true;
        foreach (Renderer r in renderery)
        {
            if (cien != null && r == cien.ShadowRenderer) continue;
            if (pierwsza) { granice = r.bounds; pierwsza = false; }
            else granice.Encapsulate(r.bounds);
        }
        dymek.transform.position = granice.center;
        dymek.Play();
        dymek.Emit(22);
        LiczbaDymkow++;
    }

    private void OnDisable()
    {
        maPoprzedniWskazujacy = false;
        if (sledzenie != null) sledzenie.SetHiddenByGesture(false);
        detektor.Reset();
        glaskanie.Reset();
        if (dymek != null) dymek.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
