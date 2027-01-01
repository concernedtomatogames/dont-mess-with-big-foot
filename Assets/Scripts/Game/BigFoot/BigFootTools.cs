using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// What Bigfoot has in his hands while he works at home: a watering can for his garden, a spoon for the yogurt and a basket for
    /// what he gathers. The cup is in <see cref="BigFootAnimation"/>.
    /// </summary>
    [RequireComponent(typeof(BigFoot))]
    public sealed class BigFootTools : MonoBehaviour
    {
        [SerializeField] GameObject wateringCan;
        [SerializeField] GameObject spoon;
        [SerializeField] GameObject basket;

        BigFoot self;

        /// <summary>For the tests: the one that he holds, or null.</summary>
        public GameObject InHand =>
            wateringCan.activeSelf ? wateringCan : spoon.activeSelf ? spoon : basket.activeSelf ? basket : null;

        void Awake()
        {
            self = GetComponent<BigFoot>();
            Hold(null);
        }

        // After his arms have moved.
        void LateUpdate()
        {
            if (!self.IsSpawned)
            {
                return;
            }

            Hold(self.State switch
            {
                BigFootState.Watering => wateringCan,
                // One hand for the cup.
                BigFootState.MakingYogurt when !BigFootMoves.HasCup(self.Since) => spoon,
                // He needs both hands for a hive.
                BigFootState.Gathering when RoutineSpot.Nearest(BigFootState.Gathering, transform.position)?.Ingredient != Ingredient.Honey => basket,
                _ => null,
            });
            if (basket.activeSelf)
            {
                // It hangs from his fingers, however he turns them.
                basket.transform.rotation = transform.rotation;
            }
        }

        void Hold(GameObject tool)
        {
            Show(wateringCan, tool);
            Show(spoon, tool);
            Show(basket, tool);
        }

        static void Show(GameObject one, GameObject held)
        {
            if (one.activeSelf != (one == held))
            {
                one.SetActive(one == held);
            }
        }
    }
}
