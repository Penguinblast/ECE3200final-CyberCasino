using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DealerPrototype;

// Private layer and render target keep this miniature table isolated from the lobby camera.
internal sealed class DiceTableVisual
{
    // Matches the forward renderer appended to UniversalRP.asset for the dice camera.
    const int ForwardRendererIndex = 1;
    readonly System.Collections.Generic.List<Material> materials = new System.Collections.Generic.List<Material>();
    static void Free(Object o)
    {
        if (!o) return;
        if (Application.isPlaying)
            Object.Destroy(o);
        else
            Object.DestroyImmediate(o);
    }

    readonly GameObject root;
    readonly Camera camera;
    readonly Transform cup;
    readonly Transform[] dice = new Transform[3];
    readonly Mesh[] dieMeshes = new Mesh[3];
    readonly Mesh cupMesh;
    readonly int[] shownTypes = {-1, -1, -1};
    internal readonly RenderTexture Texture;
    Camera sleeveCamera;
    RenderTexture sleeveTexture;
    readonly Transform[] reserves = new Transform[3];
    readonly Mesh[] reserveMeshes = new Mesh[3];
    readonly int[] reserveTypes = { -1, -1, -1 };

    readonly Material ivory, ink, red, brass;
    float motion, soundWait;
    bool alternateRattle;
    Material Mat(Color c)
    {
        var shader = Resources.Load<Shader>("DealerDice") ?? Shader.Find("Standard");
        var m = new Material(shader);
        m.color = c;
        materials.Add(m);
        return m;
    }

    GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material material)
    {
        var o = GameObject.CreatePrimitive(type);
        o.name = name;
        o.layer = 30;
        o.transform.SetParent(parent, false);
        o.transform.localPosition = pos;
        o.transform.localScale = scale;
        o.GetComponent<Renderer>().sharedMaterial = material;
        Free(o.GetComponent<Collider>());
        return o;
    }

    internal DiceTableVisual()
    {
        root = new GameObject("Dice table miniature");
        root.transform.position = new Vector3(0, -500, 0);
        ivory = Mat(new Color(.96f, .9f, .75f));
        ink = Mat(new Color(.07f, .1f, .12f));
        red = Mat(new Color(.7f, .08f, .06f));
        brass = Mat(new Color(.65f, .4f, .12f));
        for (int i = 0; i < 3; i++)
        {
            dice[i] = new GameObject("Die " + i).transform;
            dice[i].SetParent(root.transform, false);
            dieMeshes[i] = Body(dice[i]);
        }

        cup = new GameObject("Leather dice cup").transform;
        cup.SetParent(root.transform, false);
        var shell = new GameObject("Cup shell", typeof(MeshFilter), typeof(MeshRenderer));
        shell.layer = 30;
        shell.transform.SetParent(cup, false);
        cupMesh = CupMesh();
        shell.GetComponent<MeshFilter>().sharedMesh = cupMesh;
        shell.GetComponent<Renderer>().sharedMaterial = Mat(new Color(.19f, .065f, .035f));
        Shape(PrimitiveType.Cylinder, "Brass lid", cup, new Vector3(0, 2.65f, 0), new Vector3(2.1f, .045f, 2.1f), brass);
        Shape(PrimitiveType.Sphere, "Handle", cup, new Vector3(0, 2.9f, 0), new Vector3(.55f, .45f, .55f), brass);
        var cam = new GameObject("Dice miniature camera", typeof(Camera));
        cam.transform.SetParent(root.transform, false);
        camera = cam.GetComponent<Camera>();
        camera.enabled = GraphicsSettings.currentRenderPipeline != null;
        camera.cullingMask = 1 << 30;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0, 0, 0, 0);
        camera.orthographic = true;
        camera.orthographicSize = 3.5f;
        cam.transform.localPosition = new Vector3(0, 10, -12);
        cam.transform.LookAt(root.transform.position + new Vector3(0, .5f, 0));
        Texture = new RenderTexture(1100, 460, 24);
        Texture.antiAliasing = 1;
        Texture.Create();
        camera.targetTexture = Texture;
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
            camera.GetUniversalAdditionalCameraData().SetRenderer(ForwardRendererIndex);
        var light = new GameObject("Dice softbox", typeof(Light));
        light.transform.SetParent(root.transform, false);
        light.transform.localRotation = Quaternion.Euler(50, -35, 0);
        light.GetComponent<Light>().type = LightType.Directional;
        light.GetComponent<Light>().intensity = 1.3f;
        light.GetComponent<Light>().cullingMask = 1 << 30;
    }

    // A separate orthographic strip keeps the actual table dice and hit tests untouched.
    internal void UpdateSleeve(int[] types, bool visible)
    {
        if (!visible)
        {
            if (sleeveCamera) sleeveCamera.enabled = false;
            return;
        }
        if (!sleeveCamera)
        {
            var rack = new GameObject("Sleeve dice").transform;
            rack.SetParent(root.transform, false);
            rack.localPosition = Vector3.right * 30;
            sleeveCamera = new GameObject("Sleeve camera", typeof(Camera)).GetComponent<Camera>();
            sleeveCamera.transform.SetParent(rack, false);
            sleeveCamera.CopyFrom(camera);
            sleeveCamera.transform.localPosition = new Vector3(0, 5, -8);
            sleeveCamera.transform.LookAt(rack.position);
            sleeveCamera.orthographicSize = .94f;
            sleeveCamera.aspect = 3;
            sleeveTexture = new RenderTexture(384, 128, 24) { filterMode = FilterMode.Bilinear };
            sleeveTexture.Create();
            sleeveCamera.targetTexture = sleeveTexture;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
                sleeveCamera.GetUniversalAdditionalCameraData().SetRenderer(ForwardRendererIndex);
            for (int i = 0; i < reserves.Length; i++)
            {
                var die = new GameObject("Reserve " + i).transform;
                die.SetParent(rack, false);
                die.localPosition = Vector3.right * ((i - 1) * 1.88f);
                reserves[i] = die;
                reserveMeshes[i] = Body(die, types[i]);
                reserveTypes[i] = types[i];
                OrientReserve(i, types[i]);
            }
        }
        for (int i = 0; i < reserves.Length; i++)
        {
            if (reserveTypes[i] == types[i]) continue;
            reserveTypes[i] = types[i];
            BuildFaces(reserves[i], types[i]);
            OrientReserve(i, types[i]);
        }
        sleeveCamera.enabled = GraphicsSettings.currentRenderPipeline != null && Application.isPlaying;
    }

    void OrientReserve(int index, int type)
    {
        // Display a sample face from the equipment, never a concealed roll.
        int face = type == 1 ? 1 : type == 2 ? 6 : type == 3 ? 4 : type == 4 ? 5 : 2;
        reserves[index].localRotation = Quaternion.Euler(0, index == 1 ? -28 : 26, 0)
            * Quaternion.Inverse(FaceRotation(face));
    }

    internal void DrawReserve(Rect bounds, int index, int type)
    {
        if (!sleeveTexture || reserveTypes[index] != type)
        {
            PixelCasinoSkin.DrawDie(bounds, DiceTableGame.Faces[type][0], type);
            return;
        }
        GUI.DrawTextureWithTexCoords(bounds, sleeveTexture, new Rect(index / 3f, 0, 1f / 3f, 1), true);
    }

    Mesh Body(Transform parent, int type = 0)
    {
        var body = new GameObject("Rounded ivory die", typeof(MeshFilter), typeof(MeshRenderer));
        body.layer = 30;
        body.transform.SetParent(parent, false);
        var mesh = RoundedCube();
        body.GetComponent<MeshFilter>().sharedMesh = mesh;
        body.GetComponent<Renderer>().sharedMaterial = ivory;
        BuildFaces(parent, type);
        return mesh;
    }

    void BuildFaces(Transform parent, int type)
    {
        var old = new System.Collections.Generic.List<GameObject>();
        foreach (Transform child in parent)
            if (child.name.StartsWith("Face "))
                old.Add(child.gameObject);
        foreach (var child in old)
            Free(child);
        for (int f = 1; f <= 6; f++)
        {
            int value = DiceTableGame.Faces[type][f - 1];
            var face = new GameObject("Face " + f).transform;
            face.SetParent(parent, false);
            face.localRotation = FaceRotation(f);
            face.localPosition = face.localRotation * Vector3.up * .505f;
            for (int a = -1; a <= 1; a++)
                for (int b = -1; b <= 1; b++)
                {
                    bool pip = value == 1 ? a == 0 && b == 0 : value == 2 ? a == b && a != 0 : value == 3 ? a == b : value == 4 ? a != 0 && b != 0 : value == 5 ? (a != 0 && b != 0) || (a == 0 && b == 0) : a != 0;
                    if (pip)
                        Shape(PrimitiveType.Sphere, "Pip", face, new Vector3(a * .24f, 0, b * .24f), new Vector3(.145f, .018f, .145f), value == 1 || value == 4 ? red : ink);
                }
        }
    }

    Mesh RoundedCube()
    {
        const int n = 10;
        var verts = new System.Collections.Generic.List<Vector3>();
        var normals = new System.Collections.Generic.List<Vector3>();
        var indices = new System.Collections.Generic.List<int>();
        foreach (var normal in new[]{Vector3.up, Vector3.down, Vector3.forward, Vector3.back, Vector3.right, Vector3.left})
        {
            Vector3 tangent = Mathf.Abs(normal.y) > .5f ? Vector3.right : Vector3.Cross(normal, Vector3.up);
            Vector3 bitangent = Vector3.Cross(normal, tangent);
            int start = verts.Count;
            for (int y = 0; y <= n; y++)
                for (int x = 0; x <= n; x++)
                {
                    var v = normal * .5f + tangent * (x / (float)n - .5f) + bitangent * (y / (float)n - .5f);
                    var c = new Vector3(Mathf.Clamp(v.x, -.39f, .39f), Mathf.Clamp(v.y, -.39f, .39f), Mathf.Clamp(v.z, -.39f, .39f));
                    var outward = (v - c).normalized;
                    verts.Add(c + outward * .11f);
                    normals.Add(outward);
                }

            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int a = start + y * (n + 1) + x;
                    indices.AddRange(new[]{a, a + 1, a + n + 1, a + 1, a + n + 2, a + n + 1});
                }
        }

        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(indices, 0);
        return mesh;
    }

    static Quaternion FaceRotation(int f)
    {
        return f == 1 ? Quaternion.identity : f == 6 ? Quaternion.Euler(180, 0, 0) : f == 2 ? Quaternion.Euler(0, 0, 90) : f == 5 ? Quaternion.Euler(0, 0, -90) : f == 3 ? Quaternion.Euler(90, 0, 0) : Quaternion.Euler(-90, 0, 0);
    }

    Mesh CupMesh()
    {
        const int n = 48;
        var vertices = new Vector3[(n + 1) * 4];
        var triangles = new int[n * 24];
        for (int i = 0; i <= n; i++)
        {
            float a = i * Mathf.PI * 2 / n;
            for (int ring = 0; ring < 4; ring++)
            {
                float y = ring < 2 ? 0 : 2.6f;
                float radius = ring % 2 == 0 ? (y == 0 ? 1.8f : 1.1f) : (y == 0 ? 1.66f : .96f);
                vertices[i * 4 + ring] = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
            }
        }

        int k = 0;
        for (int i = 0; i < n; i++)
            foreach (var pair in new[]{new[]{0, 2}, new[]{3, 1}, new[]{1, 0}, new[]{2, 3}})
            {
                int a = i * 4 + pair[0], b = i * 4 + pair[1], c = (i + 1) * 4 + pair[0], d = (i + 1) * 4 + pair[1];
                triangles[k++] = a;
                triangles[k++] = b;
                triangles[k++] = c;
                triangles[k++] = c;
                triangles[k++] = b;
                triangles[k++] = d;
            }

        var mesh = new Mesh();
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        return mesh;
    }

    internal void Update(DiceTableGame game, float dt, bool dragging, Vector2 offset)
    {
        dragging = dragging && !game.rolled && !game.settled && !game.betting;
        if (dragging) { game.cupCovered = true; motion += dt; }
        bool exposed = game.rolled || !game.cupCovered;
        cup.GetComponentInChildren<MeshRenderer>().sharedMaterial.color = game.cupStyle == 0 ? new Color(.19f, .065f, .035f) : new Color(.55f, .32f, .1f);
        soundWait -= dt;
        if (dragging && soundWait <= 0)
        {
            alternateRattle = !alternateRattle;
            CasinoSfx.Play(alternateRattle ? CasinoCue.DiceShake : CasinoCue.DiceShakeAlt, .48f);
            soundWait = .18f;
        }

        cup.localPosition = Vector3.Lerp(cup.localPosition, new Vector3((exposed ? -4.3f : 0) + offset.x * .012f, dragging ? .15f : 0, offset.y * -.008f), 1 - Mathf.Exp(-14 * dt));
        cup.localRotation = Quaternion.Euler(dragging ? Mathf.Sin(motion * 28) * 8 : 0, 0, dragging ? Mathf.Cos(motion * 24) * 10 : 0);
        for (int i = 0; i < 3; i++)
        {
            if (shownTypes[i] != game.equipment[i])
            {
                BuildFaces(dice[i], game.equipment[i]);
                shownTypes[i] = game.equipment[i];
            }

            dice[i].localScale = Vector3.one * (exposed ? 1f : .65f);
            if (!exposed) {
                // Cube circumsphere radius < .9; keep centers safely inside the inner wall.
                Vector3 local = new Vector3((i-1)*.55f, 1f, 0);
                if (dragging) local += new Vector3(Mathf.Sin(motion*19+i*2)*.06f, Mathf.Sin(motion*23+i)*.06f, Mathf.Cos(motion*17+i*2)*.12f);
                dice[i].position = cup.TransformPoint(local);
                dice[i].rotation = cup.rotation * (dragging ? Quaternion.Euler(motion*750+i*80,motion*530,motion*910) : Quaternion.Inverse(FaceRotation(System.Array.IndexOf(DiceTableGame.Faces[game.equipment[i]], game.dice[i])+1)));
            } else {
                dice[i].localPosition = new Vector3((i-1)*1.65f,.55f,0);
                dice[i].localRotation = Quaternion.Inverse(FaceRotation(System.Array.IndexOf(DiceTableGame.Faces[game.equipment[i]], game.dice[i])+1));
            }
        }
    }

    internal Rect CupRect(Rect area) => ProjectBounds(cup.GetComponentInChildren<MeshRenderer>().bounds,area);
    internal Rect DieRect(int index,Rect area) => ProjectBounds(dice[index].GetComponentInChildren<MeshRenderer>().bounds,area);
    Rect ProjectBounds(Bounds bounds,Rect area)
    {
        float scale = Mathf.Min(area.width / Texture.width, area.height / Texture.height);
        var origin = area.center - new Vector2(Texture.width, Texture.height) * scale * .5f;
        Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = new Vector2(float.MinValue, float.MinValue);
        for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    var p = camera.WorldToViewportPoint(bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z)));
                    var q = origin + new Vector2(p.x * Texture.width, (1 - p.y) * Texture.height) * scale;
                    lo = Vector2.Min(lo, q);
                    hi = Vector2.Max(hi, q);
                }

        return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
    }

    internal void Render()
    {
        if (GraphicsSettings.currentRenderPipeline == null)
        {
            camera.Render();
            if (sleeveCamera) sleeveCamera.Render();
        }
        else if (!Application.isPlaying)
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = Texture });
    }

    internal void Dispose()
    {
        if (root) root.SetActive(false);
        if (camera) camera.targetTexture = null;
        if (sleeveCamera) sleeveCamera.targetTexture = null;
        if (sleeveTexture) sleeveTexture.Release();
        Free(sleeveTexture);
        foreach (var mesh in reserveMeshes) Free(mesh);
        Free(root);
        foreach (var mesh in dieMeshes) Free(mesh);
        Free(cupMesh);
        if (Texture) Texture.Release();
        Free(Texture);
        foreach (var m in materials)
            Free(m);
    }
}
