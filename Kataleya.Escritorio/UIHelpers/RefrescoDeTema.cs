namespace Kataleya.Escritorio.UIHelpers;

/// <summary>
/// Al cambiar de tema, MAUI deja con el color anterior los controles cuyo estilo o disparador
/// (DataTrigger) usó un DynamicResource y luego se desactivó: p. ej. una tarjeta que estuvo
/// «Completo» (verde) seguía oscura en el tema claro. Volver a asignar el estilo y los
/// disparadores hace que se vuelvan a leer los recursos del tema actual.
/// </summary>
public static class RefrescoDeTema
{
    public static void RefrescarPaginasAbiertas()
    {
        if (Shell.Current is null)
        {
            return;
        }

        foreach (var pagina in Shell.Current.Navigation.NavigationStack.Concat(Shell.Current.Navigation.ModalStack))
        {
            if (pagina is not null)
            {
                Refrescar(pagina);
            }
        }
    }

    public static void Refrescar(Element raiz)
    {
        if (raiz is VisualElement visual)
        {
            if (visual.Style is { } estilo)
            {
                visual.Style = null;
                visual.Style = estilo;
            }

            if (visual.Triggers.Count > 0)
            {
                var disparadores = visual.Triggers.ToList();
                visual.Triggers.Clear();
                foreach (var disparador in disparadores)
                {
                    visual.Triggers.Add(disparador);
                }
            }
        }

        foreach (var hijo in ((IElementController)raiz).LogicalChildren)
        {
            Refrescar(hijo);
        }
    }
}
