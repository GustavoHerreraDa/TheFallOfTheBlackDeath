using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(CharacterController))]
public class RastroHuellasDecal : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private DecalProjector prefabDecalHuella;
    [SerializeField] private LayerMask mascaraPiso;
    [SerializeField] private ParticleSystem particulasSalpicadura;

    [Header("Configuración de Pisadas")]
    [SerializeField] private int maxPasosConSangre = 6;
    [SerializeField] private float distanciaEntrePasos = 0.65f;
    [SerializeField] private float separacionLateralPies = 0.12f;
    [SerializeField] private float duracionDesvanecimiento = 4f;
    [SerializeField] private string tagCharco = "BloodPuddle";

    private CharacterController _controller;
    private Vector3 _ultimaPosicion;
    private float _distanciaAcumulada;
    private int _pasosRestantes;
    private bool _esPieIzquierdo;
    private bool _enCharco;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _ultimaPosicion = transform.position;
    }

    private void Update()
    {
        if (_pasosRestantes <= 0)
        {
            _ultimaPosicion = transform.position;
            return;
        }

        // Medimos solo desplazamiento horizontal para ignorar saltos o caída
        Vector3 deltaHorizontal = transform.position - _ultimaPosicion;
        deltaHorizontal.y = 0f;
        _ultimaPosicion = transform.position;

        // Solo acumulamos pasos si hay velocidad horizontal real
        Vector3 velHorizontal = new Vector3(_controller.velocity.x, 0f, _controller.velocity.z);
        if (velHorizontal.sqrMagnitude < 0.05f) return;

        _distanciaAcumulada += deltaHorizontal.magnitude;

        if (_distanciaAcumulada >= distanciaEntrePasos)
        {
            _distanciaAcumulada = 0f;
            IntentarProyectarHuella();
        }
    }

    private void IntentarProyectarHuella()
    {
        if (prefabDecalHuella == null) return;

        float offsetLateral = _esPieIzquierdo ? -separacionLateralPies : separacionLateralPies;
        Vector3 origenRayo = transform.position + transform.right * offsetLateral + Vector3.up * 0.3f;

        // Verificamos que el pie realmente esté sobre el piso (evita huellas en el aire al saltar)
        if (!Physics.Raycast(origenRayo, Vector3.down, out RaycastHit hit, 0.6f, mascaraPiso))
            return;

        Vector3 posicionDecal = hit.point + hit.normal * 0.05f;
        Quaternion rotacionDecal = Quaternion.LookRotation(-hit.normal, transform.forward);

        DecalProjector decal = Instantiate(prefabDecalHuella, posicionDecal, rotacionDecal);
        decal.uvScale = new Vector2(_esPieIzquierdo ? -1f : 1f, 1f);

        float intensidad = (float)_pasosRestantes / maxPasosConSangre;
        decal.fadeFactor = intensidad;
        StartCoroutine(DesvanecerYDestruir(decal, intensidad));

        if (_enCharco && particulasSalpicadura != null)
        {
            particulasSalpicadura.transform.position = hit.point;
            particulasSalpicadura.Play();
        }

        _esPieIzquierdo = !_esPieIzquierdo;
        if (!_enCharco) _pasosRestantes--;
    }

    private IEnumerator DesvanecerYDestruir(DecalProjector decal, float opacidadInicial)
    {
        float elapsed = 0f;

        while (elapsed < duracionDesvanecimiento && decal != null)
        {
            elapsed += Time.deltaTime;
            decal.fadeFactor = Mathf.Lerp(opacidadInicial, 0f, elapsed / duracionDesvanecimiento);
            yield return null;
        }

        if (decal != null)
            Destroy(decal.gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(tagCharco)) return;

        _enCharco = true;
        _pasosRestantes = maxPasosConSangre;
        _distanciaAcumulada = distanciaEntrePasos; // Marca la primera pisada apenas pisa el charco
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag(tagCharco)) return;

        _enCharco = false;
    }
}