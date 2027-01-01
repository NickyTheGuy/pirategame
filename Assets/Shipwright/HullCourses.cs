using UnityEngine;

namespace PirateGame.Shipwright
{
    // A run follows one original strake between openings. Each section is
    // the outer pair of arrises in deck coordinates, even on a dock display.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Shared immutable model data.
    public sealed class HullCourses : ScriptableObject
    {
        [System.Serializable]
        public struct Run
        {
            public int count;
            public Color32 paint;
            public bool moulding;
        }

        public Run[] runs;
        public Vector3[] edges;

        static HullCourses[] book;
        internal static HullCourses For(DeckJoinery plan)
        {
            if(plan==null || plan.Pirate!=null && plan.Tier==1) return null;
            if(book==null || book.Length==0 || !book[0])
                book=Resources.LoadAll<HullCourses>("Brightwork");
            string key=plan.Fleet.ToString()+plan.Tier;
            foreach(var courses in book)
                if(courses.name==key) return courses;
            throw new System.IO.InvalidDataException("Missing hull courses for "+key);
        }
    }
}
