using UnityEngine;

// Oyun sahnesinin görsel ortamını runtime'da oluşturur:
// zemin, şerit çizgileri, ağaçlar, bitiş kapısı
public class EnvironmentBuilder : MonoBehaviour
{
    void Awake()
    {
        // Herhangi bir alt nesnede Renderer varsa zaten inşa edilmiş — atla
        if (GetComponentInChildren<Renderer>() != null) return;

        // Boş placeholder GOs varsa temizle
        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);

        BuildGround();
        BuildTrees();
        BuildFinishLine();
    }

    Material MakeMat(Color c)
    {
        var sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        var m = new Material(sh);
        m.color = c;
        return m;
    }

    void BuildGround()
    {
        // Uzun yeşil zemin
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = "Zemin";
        g.transform.parent   = transform;
        g.transform.position = new Vector3(0f, -0.16f, 130f);
        g.transform.localScale = new Vector3(9f, 0.3f, 275f);
        g.GetComponent<Renderer>().material = MakeMat(new Color(0.33f, 0.6f, 0.27f));

        // Şerit çizgileri
        AddStripe(-1.25f);
        AddStripe( 1.25f);
    }

    void AddStripe(float x)
    {
        var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
        s.name = "SeritCizgi";
        s.transform.parent   = transform;
        s.transform.position = new Vector3(x, 0.02f, 130f);
        s.transform.localScale = new Vector3(0.12f, 0.04f, 275f);
        s.GetComponent<Renderer>().material = MakeMat(new Color(1f, 1f, 1f, 0.7f));
        Object.Destroy(s.GetComponent<Collider>());
    }

    void BuildTrees()
    {
        for (int i = 0; i < 16; i++)
        {
            float z = 5f + i * 16f;
            AddTree(-5.2f, z);
            AddTree( 5.2f, z);
        }
    }

    void AddTree(float x, float z)
    {
        var root = new GameObject("Agac");
        root.transform.parent   = transform;
        root.transform.position = new Vector3(x, 0f, z);

        var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        trunk.transform.parent        = root.transform;
        trunk.transform.localPosition = new Vector3(0f, 0.55f, 0f);
        trunk.transform.localScale    = new Vector3(0.22f, 0.55f, 0.22f);
        trunk.GetComponent<Renderer>().material = MakeMat(new Color(0.42f, 0.27f, 0.1f));
        Object.Destroy(trunk.GetComponent<Collider>());

        var top = GameObject.CreatePrimitive(PrimitiveType.Cube);
        top.transform.parent        = root.transform;
        top.transform.localPosition = new Vector3(0f, 1.55f, 0f);
        top.transform.localScale    = new Vector3(0.95f, 1.1f, 0.95f);
        top.transform.Rotate(0f, 45f, 0f);
        top.GetComponent<Renderer>().material = MakeMat(new Color(0.13f, 0.52f, 0.18f));
        Object.Destroy(top.GetComponent<Collider>());
    }

    void BuildFinishLine()
    {
        float z = 264f;

        // Sol ve sağ direk
        foreach (float xp in new[] { -3.8f, 3.8f })
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.name = "BitisDerek";
            p.transform.parent   = transform;
            p.transform.position = new Vector3(xp, 2.2f, z);
            p.transform.localScale = new Vector3(0.4f, 4.4f, 0.4f);
            p.GetComponent<Renderer>().material = MakeMat(Color.white);
            Object.Destroy(p.GetComponent<Collider>());
        }

        // Üst bar (sarı)
        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.name = "BitisBar";
        bar.transform.parent   = transform;
        bar.transform.position = new Vector3(0f, 4.6f, z);
        bar.transform.localScale = new Vector3(8f, 0.45f, 0.4f);
        bar.GetComponent<Renderer>().material = MakeMat(Color.yellow);
        Object.Destroy(bar.GetComponent<Collider>());

        // "BİTİŞ" yazısı yerine renkli pankart blokları
        for (int i = 0; i < 5; i++)
        {
            var flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flag.transform.parent   = transform;
            flag.transform.position = new Vector3(-2f + i, 5.3f, z);
            flag.transform.localScale = new Vector3(0.8f, 0.5f, 0.1f);
            Color fc = i % 2 == 0 ? Color.red : Color.white;
            flag.GetComponent<Renderer>().material = MakeMat(fc);
            Object.Destroy(flag.GetComponent<Collider>());
        }
    }
}
