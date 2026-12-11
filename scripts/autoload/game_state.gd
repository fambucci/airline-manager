extends Node
## Global game state: money, date, and the player's airline.

signal money_changed(new_amount: int)
signal day_advanced(day: int)

var airline_name: String = "New Airline"
var money: int = 5_000_000
var day: int = 1


func add_money(amount: int) -> void:
	money += amount
	money_changed.emit(money)


func advance_day() -> void:
	day += 1
	day_advanced.emit(day)
