namespace Domain.Enums;

public enum Unit { Piece, Bag, Kg, Ton, Meter, SquareMeter, CubicMeter, Liter, Pack, Roll, Sheet }

/// <summary>CostChange — владелец указал себестоимость: количество 0, новая цена в UnitCost.</summary>
public enum StockMovementType { Purchase, Sale, SaleVoid, Return, Adjustment, Opening, CostChange, PurchaseVoid }

/// <summary>Документ, из-за которого изменился склад.</summary>
public enum StockRefType { Product, Purchase, Sale, Adjustment }

public enum SaleStatus { Completed, Voided }

/// <summary>Приход и расход: ошибочную запись отменяют, а не удаляют.</summary>
public enum DocumentStatus { Completed, Voided }

public enum CustomerLedgerType { Debt, Payment, Adjustment, DebtVoid }

public enum SupplierLedgerType { Debt, Payment, Adjustment, DebtVoid }

public enum ProductRequestStatus { Open, InShoppingList, Bought, Rejected }

public enum ShoppingTripStatus { Draft, InProgress, Done }

public enum CashMovementType { In, Out }

public enum NotificationKind { LowStock, CustomerDebtDue, SupplierDebtDue }
