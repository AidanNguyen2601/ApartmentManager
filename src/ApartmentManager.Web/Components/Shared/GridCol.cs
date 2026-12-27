using Microsoft.AspNetCore.Components;

namespace ApartmentManager.Web.Components.Shared;

/// <summary>Khai báo một cột của <see cref="AppGrid{T}"/>. Không tự hiển thị gì; lưới đọc thông tin và vẽ.</summary>
public sealed class GridCol<T> : ComponentBase, IDisposable
{
    [CascadingParameter] private AppGrid<T>? Grid { get; set; }

    /// <summary>Mã cột cố định (dùng để lưu bố cục). Mặc định lấy theo tiêu đề.</summary>
    [Parameter] public string? Key { get; set; }
    [Parameter, EditorRequired] public string Title { get; set; } = "";
    [Parameter] public RenderFragment<T>? ChildContent { get; set; }
    /// <summary>Cột số: căn phải.</summary>
    [Parameter] public bool Num { get; set; }
    /// <summary>Không cho ẩn (cột chính để nhận biết dòng).</summary>
    [Parameter] public bool Required { get; set; }
    /// <summary>Mặc định ẩn, người dùng tự bật khi cần.</summary>
    [Parameter] public bool DefaultHidden { get; set; }
    /// <summary>Độ rộng ban đầu (px). Người dùng kéo đổi thì dùng giá trị đã lưu.</summary>
    [Parameter] public int? Width { get; set; }
    [Parameter] public string? CellClass { get; set; }

    public string Id => string.IsNullOrWhiteSpace(Key) ? Title : Key!;

    protected override void OnInitialized() => Grid?.AddColumn(this);
    public void Dispose() => Grid?.RemoveColumn(this);
}
