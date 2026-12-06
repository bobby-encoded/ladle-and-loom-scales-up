"""The reporting module's interface. Reporting owns no tables; it asks the modules that do."""
from shop.reporting.sales_report.handler import sales_report

__all__ = ["sales_report"]
