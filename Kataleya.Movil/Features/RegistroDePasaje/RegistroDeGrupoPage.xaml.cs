using Kataleya.Escritorio.Components.Common;
using Kataleya.Escritorio.Features.RegistroDePasaje;
using Kataleya.Movil.Components;

namespace Kataleya.Movil.Features.RegistroDePasaje;

public partial class RegistroDeGrupoPage : PaginaMovil
{
    public RegistroDeGrupoPage(RegistroDeGrupoViewModel modelo)
    {
        InitializeComponent();
        BindingContext = modelo;
        modelo.DialogoSolicitado += AlSolicitarDialogo;
        modelo.PropertyChanged += (_, argumentos) =>
        {
            if (argumentos.PropertyName is nameof(RegistroDeGrupoViewModel.EsPaso2)
                or nameof(RegistroDeGrupoViewModel.MensajeDeExito))
            {
                _ = Desplazamiento.ScrollToAsync(0, 0, true);
            }
        };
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
