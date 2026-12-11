using UnityEngine;

internal static class CasinoCharacterArt
{
    // The atlas follows the archived source order, starting at sheet 02. Sheet 01 is story-only.
    internal enum Look
    {
        OfficeClerk, HoodieVisitor, GreyHairedVisitor, Courier, CorporateAide, NeonHair,
        CyberMechanic, MarketCook, CorporateGuest, HelmetGuard, CasinoDealer, PinkPunk,
        TechHoodie, RedJacket, StreetRegular, Ichiro, BandanaGuest
    }

    static readonly Look[] patronLooks = { Look.HoodieVisitor, Look.BandanaGuest, Look.GreyHairedVisitor,
        Look.NeonHair, Look.TechHoodie, Look.CorporateGuest };
    internal static Look PatronLook(int index) => patronLooks[index];

    internal enum Facing { Front, Right, Back }

    const int CellWidth = 78;
    const int CellHeight = 144;
    const int CharactersPerRow = 3;
    const int Directions = 3;
    static readonly Sprite[,] frames = new Sprite[(int)Look.BandanaGuest + 1, Directions];
    static Texture2D atlas;
    static readonly Look[] guestLooks =
    {
        Look.CorporateGuest, Look.BandanaGuest, Look.OfficeClerk, Look.PinkPunk, Look.MarketCook,
        Look.GreyHairedVisitor, Look.CyberMechanic, Look.StreetRegular, Look.Courier, Look.HoodieVisitor,
        Look.RedJacket, Look.TechHoodie, Look.NeonHair, Look.CyberMechanic, Look.MarketCook,
        Look.GreyHairedVisitor, Look.OfficeClerk, Look.Courier, Look.CorporateAide, Look.HoodieVisitor,
        Look.BandanaGuest, Look.TechHoodie, Look.NeonHair, Look.RedJacket, Look.CorporateGuest,
        Look.GreyHairedVisitor, Look.CorporateAide, Look.CyberMechanic, Look.PinkPunk
    };

    internal static Sprite Guest(int identity) =>
        SpriteFor(identity > 0 ? guestLooks[(identity - 1) % guestLooks.Length] : Look.OfficeClerk);

    internal static Sprite SpriteFor(Look look, Facing facing = Facing.Front)
    {
        int actor = (int)look;
        int direction = (int)facing;
        if (frames[actor, direction]) return frames[actor, direction];
        if (!atlas) atlas = Resources.Load<Texture2D>("CasinoCast");
        if (!atlas) return null;

        int x = (actor % CharactersPerRow * Directions + direction) * CellWidth;
        int y = atlas.height - (actor / CharactersPerRow + 1) * CellHeight;
        var sprite = Sprite.Create(atlas, new Rect(x, y, CellWidth, CellHeight),
            new Vector2(.5f, 4f / CellHeight), 100f, 0, SpriteMeshType.FullRect);
        sprite.name = look + " " + facing;
        frames[actor, direction] = sprite;
        return sprite;
    }

    static Texture2D walkAtlas;
    static readonly Sprite[,] walkFrames = new Sprite[(int)Look.BandanaGuest + 1, 4];

    static Sprite WalkFrame(Look look, int frame)
    {
        int actor = (int)look;
        if (walkFrames[actor, frame]) return walkFrames[actor, frame];
        if (!walkAtlas) walkAtlas = Resources.Load<Texture2D>("CasinoWalk");
        if (!walkAtlas) return null;
        int x = (actor % CharactersPerRow * 4 + frame) * CellWidth;
        int y = walkAtlas.height - (actor / CharactersPerRow + 1) * CellHeight;
        return walkFrames[actor, frame] = Sprite.Create(walkAtlas, new Rect(x, y, CellWidth, CellHeight),
            new Vector2(.5f, 4f / CellHeight), 100f, 0, SpriteMeshType.FullRect);
    }

    internal static float Walk(SpriteRenderer renderer, Look look, Vector2 delta, ref float distance)
    {
        distance = Mathf.Repeat(distance + delta.magnitude, 1.2f);
        if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
        {
            int frame = (delta.x < 0f ? 2 : 0) + (distance < .3f || distance >= .9f ? 0 : 1);
            var sprite = WalkFrame(look, frame);
            if (sprite)
            {
                renderer.flipX = false;
                if (renderer.sprite != sprite) renderer.sprite = sprite;
                return 0f;
            }
        }
        Face(renderer, look, delta);
        return Mathf.Abs(Mathf.Sin(distance * Mathf.PI / .6f)) * .045f;
    }

    internal static void Face(SpriteRenderer renderer, Look look, Vector2 motion)
    {
        bool sideways = Mathf.Abs(motion.x) > Mathf.Abs(motion.y);
        Facing facing = sideways ? Facing.Right : motion.y > 0f ? Facing.Back : Facing.Front;
        var sprite = SpriteFor(look, facing);
        if (!sprite) return;
        if (renderer.sprite != sprite) renderer.sprite = sprite;
        renderer.flipX = sideways && motion.x < 0f;
    }

    internal static void DrawGuestPortrait(Rect area, int identity) => DrawPortrait(area, Guest(identity), headOnly: true);

    internal static void DrawPortrait(Rect area, Sprite sprite, bool headOnly = false)
    {
        if (!sprite || Event.current.type != EventType.Repaint) return;
        Rect pixels = sprite.rect;
        if (headOnly) pixels.yMin += pixels.height * .57f;
        float scale = Mathf.Min(area.width / pixels.width, area.height / pixels.height);
        Vector2 size = pixels.size * scale;
        var texture = sprite.texture;
        var uv = new Rect(pixels.x / texture.width, pixels.y / texture.height,
            pixels.width / texture.width, pixels.height / texture.height);
        GUI.DrawTextureWithTexCoords(new Rect(area.center - size * .5f, size), texture, uv, true);
    }
}
