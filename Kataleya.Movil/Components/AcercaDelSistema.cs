namespace Kataleya.Movil.Components;

/// <summary>Contenido de «Acerca del sistema» en el celular (IU-P02, hoja inferior).</summary>
public static class AcercaDelSistema
{
    public static View Crear()
    {
        var contenido = new VerticalStackLayout { Spacing = 4 };
        contenido.Children.Add(Texto("Aplicación móvil de la Agencia Kataleya VIP", 19, "InterSemiBold", "Texto"));
        contenido.Children.Add(Texto(
            $"Módulo de Reservas y Venta de Pasajes · versión {AppInfo.Current.VersionString}",
            13, "InterMedium", "TextoSuave", new Thickness(0, 8, 0, 0)));
        contenido.Children.Add(Texto("Empresa Turismo VIP Kataleya SV E.I.R.L.", 13, "InterMedium", "TextoSuave"));

        contenido.Children.Add(Texto("Software en uso", 15, "InterSemiBold", "Texto", new Thickness(0, 14, 0, 2)));
        contenido.Children.Add(Fila("Sistema operativo", $"Android {DeviceInfo.Current.VersionString} ({DeviceInfo.Current.Model})"));
        contenido.Children.Add(Fila("Plataforma", ".NET 10.0 LTS"));
        contenido.Children.Add(Fila("Interfaz", ".NET MAUI 10.0"));
        contenido.Children.Add(Fila("Web API", "ASP.NET Core de .NET 10.0, en Render"));
        contenido.Children.Add(Fila("Base de datos", "PostgreSQL, en Supabase"));
        contenido.Children.Add(Fila("Controlador de la base", "Npgsql 10.0"));

        contenido.Children.Add(Texto("Licencias de terceros", 15, "InterSemiBold", "Texto", new Thickness(0, 14, 0, 2)));
        contenido.Children.Add(Fila("CommunityToolkit.Mvvm", "MIT"));
        contenido.Children.Add(Fila(".NET MAUI", "MIT"));
        contenido.Children.Add(Fila("Npgsql", "PostgreSQL License"));
        contenido.Children.Add(Fila("Fuente Inter", "SIL Open Font License 1.1"));

        contenido.Children.Add(Texto(
            "Si algo no funciona, anote la versión y avise al equipo de soporte.",
            12, "InterRegular", "TextoSuave", new Thickness(0, 12, 0, 0)));

        return new ScrollView { MaximumHeightRequest = 520, Content = contenido };
    }

    private static Grid Fila(string etiqueta, string valor)
    {
        var fila = new Grid
        {
            ColumnDefinitions = { new(new GridLength(150)), new(GridLength.Star) },
            ColumnSpacing = 8
        };
        fila.Add(Texto(etiqueta, 13, "InterRegular", "TextoSuave"), 0);
        fila.Add(Texto(valor, 13, "InterMedium", "Texto"), 1);
        return fila;
    }

    private static Label Texto(string texto, double tamano, string fuente, string color, Thickness? margen = null)
    {
        var etiqueta = new Label
        {
            Text = texto,
            FontSize = tamano,
            FontFamily = fuente,
            Margin = margen ?? Thickness.Zero
        };
        etiqueta.SetDynamicResource(Label.TextColorProperty, color);
        return etiqueta;
    }
}
