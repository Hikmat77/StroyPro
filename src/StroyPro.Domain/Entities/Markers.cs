namespace StroyPro.Domain.Entities;

/// <summary>Запись журнала: после создания её нельзя ни изменить, ни удалить.</summary>
public interface IAppendOnly;

/// <summary>Запись можно менять, но нельзя удалять физически.</summary>
public interface INeverDeleted;
