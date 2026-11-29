using CommunityToolkit.Mvvm.ComponentModel;

namespace Wichi.Core;

/// <summary>ForkOf/ForkMsg/ForkType: de qué conversación nació esta rama y en qué mensaje («before» = justo antes de él, «through» = hasta él).
/// RevertMsg/RevertFiles: reversión preparada (todavía sin aplicar) y cuántos archivos deshace.</summary>
public record SessionInfo(string Id, string Title, long Updated, string Directory, string Model, bool Archived = false,
    string ForkOf = "", string ForkMsg = "", string ForkType = "", string RevertMsg = "", int RevertFiles = 0, long Created = 0, string Agent = "", string Mode = "", bool Team = false, string ParentId = "", string Member = "");

/// <summary>Un agente de Wichi (de los que vienen de fábrica o los de tu perfil), para elegirlo en la conversación.</summary>
public record AgentOption(string Id, string Name, string Description);

public record ModelInfo(string Id, string ProviderId, string Name)
{
    public string Label => string.IsNullOrWhiteSpace(Name) ? Id : Name;
    public string Full => ProviderId + "/" + Id;
}

public record Attachment(string Name, string Mime, string? DataUri, string? InlineText, long Size = 0);

public record PermissionReq(string Id, string SessionId, string Action, List<string> Resources, string Message);

/// <summary>Un backend guardado. Kind: «cowork» (servidor en la nube, Render) o «local» (el PC del propio usuario).</summary>
public record Server(string Name, string Url, string Password, string Kind = "local", string User = "opencode")
{
    public bool IsCowork => Kind == "cowork";
}

/// <summary>Elementos del chat. Son observables para que el texto en directo se actualice sin recrear la lista.</summary>
public abstract partial class ChatItem : ObservableObject
{
    public string Key { get; init; } = "";
}

public sealed partial class UserItem : ChatItem
{
    public string Text { get; init; } = "";
    public List<string> Files { get; init; } = new();
}

public sealed partial class TextItem : ChatItem
{
    [ObservableProperty] private string _text = "";
}

public sealed partial class ReasoningItem : ChatItem
{
    [ObservableProperty] private string _text = "";
}

public sealed partial class ToolItem : ChatItem
{
    [ObservableProperty] private string _name = "herramienta";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _detail = "";
    [ObservableProperty] private string _summary = "";
}

public sealed partial class NoteItem : ChatItem
{
    public string Text { get; init; } = "";
}

/// <summary>Varias herramientas / razonamientos seguidos, agrupados en una línea plegable (como en la app móvil).</summary>
public sealed partial class WorkGroupItem : ChatItem
{
    public System.Collections.ObjectModel.ObservableCollection<ChatItem> Items { get; } = new();

    public WorkGroupItem()
    {
        Items.CollectionChanged += (_, e) =>
        {
            if (e.NewItems != null) foreach (var n in e.NewItems.OfType<ToolItem>()) n.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(Title));
        };
    }

    public string Title
    {
        get
        {
            int tools = Items.Count(i => i is ToolItem);
            int thoughts = Items.Count(i => i is ReasoningItem);
            var parts = new List<string>();
            if (thoughts > 0) parts.Add("Razonamiento");
            if (tools > 0) parts.Add(tools == 1 ? "1 herramienta" : tools + " herramientas");
            var running = Items.OfType<ToolItem>().LastOrDefault(t => t.Status is "ejecutando" or "preparando");
            var s = string.Join(" · ", parts);
            return running != null ? s + " — " + running.Name + "…" : s;
        }
    }
}
