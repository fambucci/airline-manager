extends Control

@onready var _money_label: Label = %MoneyLabel
@onready var _day_label: Label = %DayLabel


func _ready() -> void:
	GameState.money_changed.connect(func(_m: int) -> void: _refresh())
	GameState.day_advanced.connect(func(_d: int) -> void: _refresh())
	%NextDayButton.pressed.connect(GameState.advance_day)
	_refresh()


func _refresh() -> void:
	_money_label.text = "Cash: $%s" % String.num_int64(GameState.money)
	_day_label.text = "Day %d" % GameState.day
