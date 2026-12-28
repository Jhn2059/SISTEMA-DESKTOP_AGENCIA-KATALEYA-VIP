using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.RegistroDePasaje;
using Kataleya.Movil.Components;

namespace Kataleya.Movil.Features.RegistroDePasaje;

public partial class RegistroDeGrupoPage : PaginaMovil
{
    private readonly RegistroDeGrupoViewModel _modelo;

    public RegistroDeGrupoPage(RegistroDeGrupoViewModel modelo)
    {
        InitializeComponent();
        _modelo = modelo;
        // El grupo puede salir de un lugar que no está en la lista, o ir a él (RF-31).
        ListaOrigen.CrearDesdeTexto = ListaDestino.CrearDesdeTexto = texto => texto;
        BindingContext = modelo;
        modelo.DialogoSolicitado += AlSolicitarDialogo;
        MostrarElPrimerError(modelo, Desplazamiento);
        modelo.PropertyChanged += (_, argumentos) =>
        {
            AcomodarCabecera();
            if (argumentos.PropertyName is nameof(RegistroDeGrupoViewModel.EsPaso2)
                or nameof(RegistroDeGrupoViewModel.MensajeDeExito))
            {
                _ = Desplazamiento.ScrollToAsync(0, 0, true);
            }
        };
        AcomodarCabecera();
    }

    // Al modificar un grupo guardado no se cambia a pasajero individual.
    private void AcomodarCabecera()
    {
        Tipo.IsVisible = _modelo.EsPaso1 && _modelo.NoEsModificacion;
        Barra.Titulo = _modelo.EsModificacion ? _modelo.TituloDePantalla : "Registrar pasaje";
        Barra.ConVolver = _modelo.EsPaso2 || _modelo.EsModificacion;
    }

    private void AlVolver(object? remitente, EventArgs argumentos)
    {
        if (_modelo.EsPaso2)
        {
            _modelo.PasoAnteriorCommand.Execute(null);
        }
        else
        {
            _modelo.CancelarRegistroCommand.Execute(null);
        }
    }

    protected override bool VolverDentroDeLaPagina()
    {
        if (!_modelo.EsPaso2)
        {
            return false;
        }

        _modelo.PasoAnteriorCommand.Execute(null);
        return true;
    }

    /// <summary>Modificar un grupo guardado con los mismos pasos de su registro (RF-31).</summary>
    public void PrepararModificacion(long grupoId, Action<string>? alGuardar)
    {
        // Se abre sobre el detalle: «atrás» vuelve al detalle, no saca la app.
        EsPrincipal = false;
        ((RegistroDeGrupoViewModel)BindingContext).PrepararModificacion(grupoId, alGuardar);
    }

    // VAL-04: diálogo del diseño en lugar de un texto suelto.
    private async void AlSolicitarDialogo(object? remitente, SolicitudDeDialogo solicitud) =>
        await Dialogo.MostrarErrorAsync(solicitud.TituloCompleto, solicitud.Mensaje);
}
