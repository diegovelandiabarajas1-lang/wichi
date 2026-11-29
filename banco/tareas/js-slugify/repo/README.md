# slug
`slugify(texto)` convierte un texto en un identificador para URL:
- todo en minúsculas;
- quita los acentos y diéresis (á→a, ñ→n, ü→u);
- cualquier grupo de caracteres que no sean letras ni números se convierte en UN solo guion;
- sin guiones al principio ni al final;
- si el texto queda vacío, devuelve "n-a".
