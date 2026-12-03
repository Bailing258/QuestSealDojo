using UnityEngine;

namespace QuestSealDojo
{
    public sealed class BookSpellPreview : MonoBehaviour
    {
        GrimoireSpellDef entry;
        SpellFlow draw;
        SpellBoltVisual bolt;
        SpellImpactEffects impact;
        CompositeSpellVfx flightForm,hero,chain;
        ForbiddenArtRunner domain;
        float age;
        static readonly Vector3 source=new Vector3(.145f,.04f,0);
        static readonly Vector3 target=new Vector3(.012f,0,.02f);
        static readonly Quaternion impactRotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(target-source,Vector3.up));

        internal static BookSpellPreview Create(Transform book,GrimoireSpellDef entry,float scale)
        {
            var go=new GameObject("Selected spell performance");
            go.transform.SetParent(book,false);
            go.transform.localPosition=new Vector3(-.123f,-.007f,.120f)*scale;
            go.transform.localRotation=Quaternion.Euler(0,-10,0);
            go.transform.localScale=Vector3.one*(scale*.55f);
            var preview=go.AddComponent<BookSpellPreview>();
            preview.entry=entry;
            if(entry.forbiddenArt!=ForbiddenArtKind.None)
            {
                float size=entry.forbiddenArt==ForbiddenArtKind.BlackHole ? .026f :
                    entry.forbiddenArt==ForbiddenArtKind.SkyMeteor ? .009f : .014f;
                preview.domain=ForbiddenArtRunner.SpawnShowcase(go.transform,entry.forbiddenArt,go.transform.position,go.transform.rotation,size);
                if(entry.forbiddenArt==ForbiddenArtKind.BlackHole)preview.domain.transform.localPosition+=Vector3.down*.034f;
            }
            else
            {
                int element=entry.primaryElement;
                preview.draw=SpellFlow.Create(go.transform,SpellFlow.Stage.Charge,element);
                preview.draw.transform.localPosition=source;
                preview.draw.transform.localRotation=Quaternion.LookRotation(target-source);
                preview.draw.transform.localScale=Vector3.one*.037f;
                preview.bolt=SpellBoltVisual.Create(go.transform,element,entry.power);
                preview.bolt.transform.localScale=Vector3.one*.090f;
                preview.bolt.transform.localRotation=preview.draw.transform.localRotation;
                preview.impact=SpellImpactEffects.CreatePreview(go.transform,target,element,entry.power,.074f);
                var spec=entry.ToVfxSpec();
                preview.flightForm=CompositeSpellVfx.BookForm(preview.bolt.transform,spec,true);
                preview.hero=CompositeSpellVfx.BookForm(go.transform,spec);
                if(spec.secondaryForm>=0 && spec.secondaryForm!=spec.primaryForm)
                {
                    preview.chain=CompositeSpellVfx.BookForm(go.transform,CompositeSpellVfx.SecondarySpec(spec));
                }
            }
            preview.Sample(0);
            return preview;
        }
        void OnEnable(){age=0;if(entry!=null)Sample(0);}
        void Update(){age+=Time.deltaTime;Sample(age);}
        public void Sample(float seconds)
        {
            if(domain)
            {
                domain.SampleShowcase(Mathf.Repeat(seconds,6.8f));
                return;
            }
            float t=Mathf.Repeat(seconds,3.35f);
            draw.Sample(t*1.65f,Mathf.SmoothStep(0,1,t/.16f)*(1-Mathf.SmoothStep(0,1,(t-.67f)/.25f)));
            float flight=Mathf.Clamp01((t-.70f)/.54f);
            bool inFlight=t>=.70f && t<1.24f;
            bolt.gameObject.SetActive(inFlight);
            if(inFlight)
            {
                bolt.transform.localPosition=Vector3.Lerp(source,target,flight);
                bolt.Sample(flight*.54f,flight*3);
                flightForm.SampleParts(flight*.54f,1);
            }
            float elapsed=t-1.24f;
            bool striking=elapsed>=0 && elapsed<impact.Duration;
            impact.gameObject.SetActive(striking);
            if(striking)impact.Sample(elapsed);
            Pose(hero,elapsed);
            if(chain)Pose(chain,elapsed-.22f);
        }
        static void Pose(CompositeSpellVfx form,float time)
        {
            bool visible=time>=0 && time<1.85f;
            form.gameObject.SetActive(visible);
            if(!visible)return;
            form.SampleParts(time,1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.85f*.68f,1.85f,time)));
            form.transform.localPosition=target;
            form.transform.localScale=Vector3.one*.074f;
            form.transform.localRotation=impactRotation;
        }
    }
}
