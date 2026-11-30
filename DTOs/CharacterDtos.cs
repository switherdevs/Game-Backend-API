using System.ComponentModel.DataAnnotations;

namespace GameApi.DTOs;

public sealed class CreateCharacterRequest
{
    [Required(ErrorMessage = "Tên nhân vật không được để trống")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Tên nhân vật phải từ 2 đến 50 ký tự")]
    [RegularExpression(@"^[a-zA-Z0-9_\s\u00C0-\u1EF9-]+$", ErrorMessage = "Tên nhân vật chỉ chứa chữ cái, số, khoảng trắng hoặc dấu gạch nối")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Lớp nhân vật không được để trống")]
    public int? ClassId { get; set; }
}

public sealed class UpdateCharacterRequest
{
    [Required(ErrorMessage = "Tên nhân vật không được để trống")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Tên nhân vật phải từ 2 đến 50 ký tự")]
    [RegularExpression(@"^[a-zA-Z0-9_\s\u00C0-\u1EF9-]+$", ErrorMessage = "Tên nhân vật chỉ chứa chữ cái, số, khoảng trắng hoặc dấu gạch nối")]
    public string Name { get; set; } = string.Empty;
}

public sealed record CharacterResponse(
    int Id,
    string Name,
    int ClassId,
    string ClassName,
    int Level,
    int Hp,
    int Attack,
    int Defense,
    int AccountId,
    DateTime CreatedAt
);
