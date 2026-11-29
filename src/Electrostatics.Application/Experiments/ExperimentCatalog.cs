using System.Collections.Immutable;
using System.Text;
using Electrostatics.Application.Exchange;
using Electrostatics.Application.Scenes;
using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Physics;

namespace Electrostatics.Application.Experiments;

public sealed record ActivityGuide(string Objective, string Prediction, ImmutableArray<string> Instructions,
    ImmutableArray<string> Questions)
{
    public string ToMarkdown(string title) =>
        $"# {title}\n\n## Objetivo\n\n{Objective}\n\n## Predicción\n\n{Prediction}\n\n" +
        $"## Instrucciones\n\n{Numbered(Instructions)}\n\n## Preguntas de análisis\n\n{Numbered(Questions)}\n";

    private static string Numbered(ImmutableArray<string> items) =>
        string.Join('\n', items.Select((item, index) => $"{index + 1}. {item}"));
}

public sealed record ExperimentDefinition(string Key, Scene Original, ActivityGuide Guide);
public sealed record ActivityFile(string FileName, string ContentType, byte[] Content);
public sealed record ActivityPackage(ActivityFile Scene, ActivityFile Guide);

public static class ExperimentCatalog
{
    public static ImmutableArray<ExperimentDefinition> All { get; } =
    [
        Define(1, "carga-aislada", "Carga aislada",
            [("Fuente +", 1e-6, 0, 0)], [("A · 1 m", 1, 0), ("B · 2 m", 2, 0)],
            new("Comprobar la relación inversa al cuadrado de la magnitud del campo.",
                "Predice el factor de cambio al duplicar la distancia y el sentido del campo.",
                ["Lee Eₓ, Eᵧ y la magnitud del campo en A y B.", "Calcula |E(A)|/|E(B)| y contrasta con (2/1)².",
                 "Invierte el signo de la carga y repite la medición."],
                ["¿Qué factor obtuviste?", "¿Qué cambia en la dirección y qué se conserva en la magnitud?"])),
        Define(2, "mismo-signo", "Cargas del mismo signo",
            [("Izquierda +", 1e-6, -1, 0), ("Derecha +", 1e-6, 1, 0)],
            [("Punto medio", 0, 0), ("Fuera del eje", 0, 1)],
            new("Observar la cancelación del campo en el punto medio y la repulsión entre fuentes iguales.",
                "Predice el campo y el signo del potencial en el punto medio.",
                ["Consulta las dos contribuciones en el punto medio.", "Selecciona cada carga y compara sus fuerzas.",
                 "Compara el resultado del punto medio con la sonda fuera del eje."],
                ["¿Cómo puede anularse el campo con un potencial positivo?", "¿Qué componente se suma fuera del eje?"]),
            Layer.Forces | Layer.FieldLines),
        Define(3, "dipolo", "Dipolo eléctrico",
            [("Fuente +", 1e-6, -1, 0), ("Fuente −", -1e-6, 1, 0)],
            [("Punto medio", 0, 0), ("Mediatriz", 0, 1), ("Lado positivo", -0.5, 0.5)],
            new("Relacionar potencial nulo en la mediatriz, campo dirigido y fuerza atractiva.",
                "Predice la dirección de E en la mediatriz y los signos de V a ambos lados.",
                ["Compara el potencial y las componentes del campo en las tres sondas.",
                 "Consulta las fuerzas de ambas fuentes.", "Compara el sentido de las líneas con el signo de cada fuente."],
                ["¿Por qué se anula V en la mediatriz?", "¿Qué componente del campo permanece allí?"]),
            Layer.Forces | Layer.FieldLines | Layer.Equipotentials),
        Define(4, "superposicion-tres", "Superposición de tres cargas",
            [("A +", 1e-6, -1, 0), ("B −", -2e-6, 1, 0), ("C +", 0.5e-6, 0, 1)],
            [("Suma", 0, 0), ("Comprobación", 1, 1)],
            new("Verificar la suma de las componentes cartesianas de tres contribuciones.",
                "Estima el signo de la suma en X e Y a partir de las posiciones y signos.",
                ["Calcula a mano las tres contribuciones Eₓ y Eᵧ en la sonda Suma.",
                 "Suma las componentes y compara con la lectura total, conservando las unidades.",
                 "Repite para la segunda sonda."],
                ["¿Coincide la suma de las magnitudes con la magnitud resultante?", "¿Cuál es el efecto de cambiar el signo de B?"])),
        Define(5, "equipotenciales", "Equipotenciales",
            [("Fuente +", 1e-6, 0, 0)], [("Punto A", 1, 0), ("Punto B", 0, 1), ("Punto C", 1, 1)],
            new("Contrastar la dirección del campo con la tangente a un contorno de V constante.",
                "Predice qué sondas tienen el mismo V y cómo se orientan sus vectores.",
                ["Compara las lecturas de A, B y C y la forma de los contornos de potencial.",
                 "Identifica una tangente al contorno en un punto regular y compárala con E.",
                 "Aumenta la densidad de muestreo y comprueba que la lectura directa de la sonda se conserva."],
                ["¿Qué ángulo forman el campo y la tangente?", "¿Qué cambia al refinar la retícula?"]),
            Layer.Equipotentials | Layer.PotentialMap, [2_500, 4_500, ElectrostaticSystem.CoulombConstant * 1e-6 / Math.Sqrt(2), 8_987.5517923, 15_000])
    ];

    public const string ToolGuide = """
        # Guía breve del laboratorio

        - Selección. Inspecciona una carga o una sonda. Usa el listado para localizar entidades fuera de la vista.
        - Carga. Añade fuentes positivas, negativas o nulas y edita su etiqueta, posición y magnitud. C, mC, μC y nC se convierten a coulombs.
        - Sonda. Mide directamente en el punto elegido sin perturbar el sistema. Eₓ y Eᵧ se expresan en N/C, el ángulo se mide desde +X en radianes y V se expresa en voltios.
        - Navegación. Desplaza la vista, acerca o aleja, encuadra y vuelve al origen. Las coordenadas se expresan en metros y el eje Y crece hacia arriba.
        - Edición. Duplica, mueve o elimina entidades. Deshacer y rehacer operan sobre ediciones completas. Guarda una copia para conservar distintas variantes.
        - Capas. Las flechas indican la dirección y usan una escala de magnitud declarada. Las líneas son tangentes al campo. Los contornos marcan V constante y el mapa distingue el cero. Los signos + y − identifican cargas.
        - Fuerza y energía. La fuerza se expresa en newtons y la energía de interacción en joules. La repulsión se produce entre cargas del mismo signo y la atracción entre signos opuestos.
        - Límites. El modelo ideal usa cargas puntuales estáticas en vacío. Una lectura sobre una fuente activa queda indefinida. La densidad de líneas y el tamaño de los marcadores carecen de significado físico. Las líneas de campo no son trayectorias de partículas.
        """;

    public static ExperimentDefinition Get(string key) =>
        All.FirstOrDefault(item => item.Key == key) ?? throw new KeyNotFoundException($"No se encontró la experiencia {key}.");

    public static Scene OpenCopy(string key) => Get(key).Original.Copy();

    public static bool Reset(SceneEditor editor)
    {
        var snapshot = editor.Snapshot;
        var key = snapshot.Scene.ExperimentKey
            ?? throw new InvalidOperationException("La escena activa carece de una experiencia de origen.");
        var original = Get(key).Original;
        var restored = new Scene(snapshot.Scene.Id, original.Name, original.Charges, original.Probes,
            original.Camera, original.Display, key);
        return editor.TryReplace(snapshot, restored);
    }

    public static ActivityPackage CreatePackage(string key, Scene? scene = null)
    {
        var definition = Get(key);
        scene ??= definition.Original;
        if (scene.ExperimentKey != key)
            throw new ArgumentException("La escena debe pertenecer a la experiencia seleccionada.", nameof(scene));
        return new(new($"{key}.json", "application/json", SceneJson.Encode(scene)),
            new($"{key}.md", "text/markdown; charset=utf-8",
                Encoding.UTF8.GetBytes(definition.Guide.ToMarkdown(definition.Original.Name))));
    }

    private static ExperimentDefinition Define(int number, string key, string title,
        (string Label, double Coulombs, double X, double Y)[] sources, (string Label, double X, double Y)[] probes,
        ActivityGuide guide, Layer extra = Layer.None, ImmutableArray<double> levels = default)
    {
        Guid Id(int index, byte kind) => new(number, (short)index, 0, kind, 0, 0, 0, 0, 0, 0, 1);
        var display = new DisplaySettings();
        display = display with
        {
            EnabledLayers = display.EnabledLayers | extra,
            ContourLevels = levels.IsDefault ? display.ContourLevels : levels
        };
        var scene = new Scene(Id(0, 1), title,
            sources.Select((s, i) => new Charge(Id(i, 2), s.Label, s.Coulombs, new(s.X, s.Y))).ToImmutableArray(),
            probes.Select((p, i) => new Probe(Id(i, 3), p.Label, new(p.X, p.Y))).ToImmutableArray(),
            new Camera(Vector2D.Zero, 90), display, key);
        return new(key, scene, guide);
    }
}
