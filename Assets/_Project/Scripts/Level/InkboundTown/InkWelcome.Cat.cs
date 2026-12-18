using UnityEngine;

public sealed partial class InkWelcome
{
    BlackCatGreeter cat;
    Material catInk;

    // The greeter keeps its own gesture, changing grin and clap timing. It never
    // enters the list of faces available to the two dialogue cameras.
    public void BringCat(BlackCatGreeter prefab,Transform player,Transform parent)
    {
        if(cat||!prefab)return;
        Vector3 spot=CatSpot();
        cat=Object.Instantiate(prefab,spot,Quaternion.LookRotation(Flat(hero-spot)),parent);
        cat.player=player;
        cat.clapVolume*=.28f;
        foreach(var col in cat.GetComponentsInChildren<Collider>(true))col.enabled=false;
        if(cat.animator)cat.animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;

        // Use the same FarewellWash as the crowd, including its depth and shadow passes.
        // Only this instance changes. The greeter still swaps _BaseMap on its own.
        var shader=Shader.Find("Project/InkboundTown/Painted Surface");
        if(!shader||!cat.grinTexture)return;
        catInk=new Material(shader){name="送別 • 黑貓"};
        catInk.SetTexture("_BaseMap",cat.grinTexture);
        catInk.SetFloat("_TextureWeight",1);
        catInk.SetFloat("_Pattern",4);
        foreach(var skin in cat.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            skin.sharedMaterial=catInk;
    }

    Vector3 CatSpot()
    {
        // Prefer the player's right. Try the other side and the open street
        // when a wall or a low piece of furniture occupies the first spot.
        for(int i=0;i<8;i++)
        {
            var side=i%2==0?right:-right;
            var dir=Quaternion.AngleAxis((i/2*43+10)*(i%2==0?-1:1),Up)*side;
            var p=hero+dir*.78f;
            if(!InkboundSpace.Ground(p,out var foot,.47f)||Flat(p-foot).sqrMagnitude>.04f||
               !stage.Clear(hero+Up*.47f,foot+Up*.47f,.24f)||
               props.Exists(box=>box.SqrDistance(foot+Up*.42f)<.12f))continue;
            foot.y=Floor(foot);
            if(Mathf.Abs(foot.y-hero.y)<.43f)return foot;
        }
        var fallback=hero+forward*.68f;
        fallback.y=Floor(fallback);
        return fallback;
    }

    public void DismissCat()
    {
        if(cat)
        {
            cat.gameObject.SetActive(false);
            Object.Destroy(cat.gameObject);
            cat=null;
        }
        if(catInk)Object.Destroy(catInk);
        catInk=null;
    }
}
