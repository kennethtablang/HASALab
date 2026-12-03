<?php
class Calculator
{
    public function add(...$args): int|string
    {
        if (count($args) === 1 && is_array($args[0])) return array_sum($args[0]);
        if (is_string($args[0])) return implode("", $args);
        return array_sum($args);
    }

    public function describe(mixed $value): string
    {
        if (is_array($value)) return "list of " . count($value) . " numbers, total " . $this->add($value);
        if (is_string($value)) return "text \"{$value}\" (" . strlen($value) . " chars)";
        return "integer {$value}";
    }
}
