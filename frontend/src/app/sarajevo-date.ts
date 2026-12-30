import { Pipe, PipeTransform } from '@angular/core';

function formatter(seconds: boolean) {
  return new Intl.DateTimeFormat('en-GB', {
    timeZone: 'Europe/Sarajevo',
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    second: seconds ? '2-digit' : undefined,
    hourCycle: 'h23',
  });
}

const minutes = formatter(false);
const seconds = formatter(true);

@Pipe({ name: 'sarajevoDate' })
export class SarajevoDate implements PipeTransform {
  transform(value: string | null | undefined, showSeconds = false): string {
    if (!value) return '—';
    const date = new Date(value);
    if (Number.isNaN(date.getTime())) return '—';
    const parts = (showSeconds ? seconds : minutes).formatToParts(date);
    const { day, month, year, hour, minute, second } = Object.fromEntries(
      parts.map((part) => [part.type, part.value]),
    );
    return `${day}.${month}.${year}. ${hour}:${minute}` + (showSeconds ? ':' + second : '');
  }
}
