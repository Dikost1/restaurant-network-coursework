using System.Reflection;
using RestaurantIS.Core;

namespace RestaurantIS.App;

/// <summary>
/// Явное связывание модулей: DLL загружается во время выполнения (Assembly.LoadFrom) по имени из app_menu.dll_name,
/// класс функции ищется по имени из app_menu.function_name, создаётся его экземпляр и вызывается Execute.
/// Головной модуль не имеет ссылок на модули на этапе компиляции.
/// </summary>
public static class ModuleLoader
{
    static readonly Dictionary<string, Assembly> Loaded = new(StringComparer.OrdinalIgnoreCase);

    public static string ModulesDirectory => Path.Combine(AppContext.BaseDirectory, "Modules");

    public static Assembly LoadModule(string dllName)
    {
        if (Loaded.TryGetValue(dllName, out var asm)) return asm;
        string path = Path.Combine(ModulesDirectory, dllName + ".dll");
        if (!File.Exists(path)) throw new FileNotFoundException($"Модуль {dllName}.dll не найден в папке {ModulesDirectory}", path);
        asm = Assembly.LoadFrom(path);
        Loaded[dllName] = asm;
        return asm;
    }

    public static IModuleCommand CreateCommand(string dllName, string functionName)
    {
        var asm = LoadModule(dllName);
        var type = asm.GetTypes().FirstOrDefault(t => t.Name == functionName && typeof(IModuleCommand).IsAssignableFrom(t) && !t.IsAbstract)
                   ?? throw new MissingMethodException($"В модуле {dllName}.dll нет функции {functionName}");
        return (IModuleCommand)Activator.CreateInstance(type)!;
    }

    /// <summary>Список загруженных модулей (для окна «О программе» и отчёта).</summary>
    public static IReadOnlyDictionary<string, Assembly> LoadedModules => Loaded;
}
