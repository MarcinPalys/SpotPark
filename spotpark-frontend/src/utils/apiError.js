// Backend error shapes (see the API contract):
//   accounts       -> { success, message, errors[], requiresEmailConfirmation, roles }
//   parking spots  -> { error, errors[] }
//   reservations, availability windows, payments -> { error }
// Some messages come back in English; the known ones are translated here.
const TRANSLATIONS = [
  [/not offered by the owner/i, 'Właściciel nie udostępnia miejsca w wybranym czasie. Wybierz termin z listy wolnych terminów.'],
  [/already reserved/i, 'To miejsce jest już zarezerwowane w wybranym terminie.'],
  [/start date cannot be in the past/i, 'Godzina rozpoczęcia nie może być w przeszłości.'],
  [/cannot reserve your own/i, 'Nie możesz zarezerwować własnego miejsca.'],
  [/overlaps an existing/i, 'Ten termin nakłada się na istniejący termin dostępności.'],
  [/upcoming reservation|has reservations/i, 'W tym terminie jest nadchodząca rezerwacja — nie można go usunąć.'],
  [/payment deadline|expired/i, 'Termin płatności minął. Rezerwacja została anulowana.'],
  [/unknown or already finished payment/i, 'Ta płatność została już zakończona albo nie istnieje.'],
];

export function translateError(message) {
  if (!message) return message;
  const match = TRANSLATIONS.find(([pattern]) => pattern.test(message));
  return match ? match[1] : message;
}

/**
 * Normalises an axios error into { status, messages[], data }.
 * status 0 = the server could not be reached at all.
 */
export function getApiError(err, fallback = 'Coś poszło nie tak. Spróbuj ponownie.') {
  if (!err?.response) {
    return {
      status: 0,
      messages: ['Brak połączenia z serwerem. Sprawdź, czy backend jest uruchomiony.'],
      data: null,
    };
  }
  const { status, data } = err.response;
  const messages = [];
  if (Array.isArray(data?.errors)) {
    messages.push(...data.errors);
  } else if (data?.errors && typeof data.errors === 'object') {
    // ASP.NET model-binding errors: { errors: { Field: ["…"] } }
    messages.push(...Object.values(data.errors).flat());
  }
  if (!messages.length && data?.error) messages.push(data.error);
  if (!messages.length && data?.message) messages.push(data.message);
  if (!messages.length) {
    messages.push(status === 401 ? 'Zaloguj się, aby kontynuować.'
      : status === 403 ? 'Nie masz uprawnień do tej operacji.'
        : status === 404 ? 'Nie znaleziono zasobu.'
          : status === 502 ? 'Bramka płatności jest chwilowo niedostępna. Spróbuj za chwilę.'
            : fallback);
  }
  return { status, messages: messages.map(translateError), data };
}
