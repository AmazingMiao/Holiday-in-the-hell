using UnityEngine;

public class Pokeball : MonoBehaviour
{
    [SerializeField] private Rigidbody rb;
    [SerializeField] private float throwForce;
    [SerializeField] private int escapeFactor;
    [SerializeField] private Animator animation;
    [SerializeField] private ParticleSystem pokeballPF;
    public GameObject player;
    private GameObject pokemon;
    private int animationStage=0;
    private  bool escaped;

    private void Awake()
    {
        rb.isKinematic = true;
    }

    private void Start()
    {
        animation.speed = 0;
    }

    private void FixedUpdate()
    {
        if (pokemon != null)
        {
            switch(animationStage)
            {
                case 0:
                    rb.AddForce(Vector3.up * 2, ForceMode.Impulse);
                    animationStage = 1;
                    break;
                case 1:
                    if (rb.linearVelocity.y < 0)
                    {
                        animationStage = 2;
                    }
                    break;
                case 2:
                    rb.isKinematic = true;
                    Quaternion rotationTowardPokemon = Quaternion.LookRotation(pokemon.transform.position - transform.position, Vector3.up);
                    transform.rotation = Quaternion.Lerp(transform.rotation, rotationTowardPokemon, Time.deltaTime * 5f);
                    animation.speed = 1;
                    pokemon.SetActive(false);
                    //Unity Event Invoke animation.SetInteger("AnimationStage", 3);
                    break;
                case 3:
                    animation.SetInteger("AnimationStage", animationStage);
                    break;
                case 4:
                    Quaternion rotationTowardPlayer = Quaternion.LookRotation(player.transform.position - transform.position, Vector3.up);
                    transform.rotation = Quaternion.Lerp(transform.rotation, rotationTowardPlayer, Time.deltaTime * 5f);
                    rb.isKinematic = false;
                    break;
                case 5:
                    animation.SetInteger("AnimationStage", animationStage);
                    rb.isKinematic = true;
                    //Unity Event Invoke animation.SetInteger("AnimationStage", 6);
                    break;
                case 6:
                    
                default:
                    break;
            }
        }
    }

    public void Detach(Vector3 direction)
    {
        transform.parent = null;
        rb.isKinematic = false;
        rb.AddForce(direction * throwForce, ForceMode.Impulse);
    }

    public void InstantiatePokeflash()
    {
        ParticleSystem pf = Instantiate(pokeballPF, transform.position, Quaternion.identity);
        Destroy(pf.gameObject, pf.main.duration);
    }

    public void CheckEscape()
    {
        int r = Random.Range(1, escapeFactor);
        if (r == 1)
        {
            escaped = true;
            animation.speed = 0f;
            Capture();
        }
    }
    public void Capture()
    {
        if (escaped)
        {
            InstantiatePokeflash();
            pokemon.SetActive(true);
            Destroy(this.gameObject);
        }
        else
        {
            Destroy(pokemon);
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.tag == "Pokemon")
        {
            pokemon = collision.gameObject;
        }

        if (collision.gameObject.tag == "Ground" && animationStage == 4)
        {
            animationStage = 5;
        }
    }
    
    public void SetAnimationStage(int stage)
    {
        animationStage = stage;
    }
}
