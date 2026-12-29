using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>Height of the shelf inside the technician's locker; his things stand on it.</summary>
        private const float TechnicianLockerShelf = 1.36f;

        /// <summary>
        /// The technician's own locker, 0.5 x 1.85 x 0.5 m, its door left open: inside a shelf with the framed photo of his dog, a rail
        /// with a dark work jacket and a pair of boots. +Z is the front; pivot on the floor. The door (group <c>Door</c>) swings out to the side at -X.
        /// </summary>
        [Model(Prop.TechnicianLocker)]
        private static void BuildTechnicianLocker(Transform root)
        {
            const float width = 0.5f;
            const float height = 1.85f;
            const float depth = 0.5f;
            const float skin = 0.018f;
            float x1 = width / 2f;
            float z1 = depth / 2f;
            var body = new MeshBuilder();
            body.AddBox(new Vector3(-x1, 0f, -z1), new Vector3(-x1 + skin, height, z1));
            body.AddBox(new Vector3(x1 - skin, 0f, -z1), new Vector3(x1, height, z1));
            body.AddBox(new Vector3(-x1 + skin, 0f, -z1), new Vector3(x1 - skin, height, -z1 + skin));
            body.AddBox(new Vector3(-x1 + skin, 0.04f, -z1 + skin), new Vector3(x1 - skin, 0.07f, z1));
            body.AddBox(new Vector3(-x1 + skin, height - 0.03f, -z1 + skin), new Vector3(x1 - skin, height, z1));
            body.AddBox(new Vector3(-x1 + skin, TechnicianLockerShelf - 0.02f, -z1 + skin), new Vector3(x1 - skin, TechnicianLockerShelf, z1 - 0.02f));
            body.Attach("Body", root, SurfaceMaterial.LockerBody);

            var door = ModelUtility.CreateGroup("Door", root);
            door.localPosition = new Vector3(-x1, 0f, z1);
            door.localRotation = Quaternion.Euler(0f, -105f, 0f);
            var leaf = new MeshBuilder();
            leaf.AddBox(new Vector3(0.002f, 0.07f, 0f), new Vector3(width - 0.004f, height - 0.03f, 0.016f));
            leaf.Attach("Leaf", door, SurfaceMaterial.LockerDoor);

            var rail = new MeshBuilder();
            AddRod(rail, new Vector3(-x1 + skin, 1.27f, -0.02f), new Vector3(x1 - skin, 1.27f, -0.02f), 0.008f);
            rail.AddTube(new[] { new Vector3(0.02f, 1.28f, -0.02f), new Vector3(0.02f, 1.22f, -0.02f), new Vector3(-0.11f, 1.18f, -0.02f) }, 0.004f, 6, Vector3.zero, Quaternion.identity);
            rail.Attach("Rail", root, SurfaceMaterial.Chrome);

            var jacket = new MeshBuilder();
            jacket.AddRoundedSlab(new Vector3(-0.05f, 0.95f, -0.08f), 0.32f, 0.6f, 0.08f, 0.1f, 0.02f, 4, true);
            jacket.Attach("Jacket", root, SurfaceMaterial.Upholstery);
            var stripe = new MeshBuilder();
            stripe.AddBox(new Vector3(-0.2f, 0.85f, 0.021f), new Vector3(0.1f, 0.885f, 0.023f));
            stripe.Attach("Stripe", root, SurfaceMaterial.SafetyYellow);

            var boots = new MeshBuilder();
            foreach (float x in new[] { -0.09f, 0.08f })
            {
                boots.AddRoundedBlock(new Vector3(x, 0.07f, 0.04f), 0.11f, 0.24f, 0.05f, 0.09f, 0.02f);
                boots.AddRoundedBlock(new Vector3(x, 0.16f, -0.02f), 0.1f, 0.12f, 0.04f, 0.1f, 0.02f);
            }
            boots.Attach("Boots", root, SurfaceMaterial.BlackHousing);

            // The photo of his dog, in the same frame as the one on the office desk.
            var photo = ModelUtility.CreateGroup("DogPhoto", root);
            photo.localPosition = new Vector3(0.03f, TechnicianLockerShelf, 0.12f);
            BuildFramedPicture(photo, SurfaceMaterial.DogPhoto);

            AddBoxCollider(root, new Vector3(0f, height / 2f, 0f), new Vector3(width, height, depth));
        }
    }
}
