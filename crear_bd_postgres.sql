CREATE TABLE usuarios (
    id_usuario SERIAL PRIMARY KEY,
    email VARCHAR(100) NOT NULL,
    password VARCHAR(64) NOT NULL,
    token VARCHAR(40),
    nombre VARCHAR(100) NOT NULL,
    apellido_paterno VARCHAR(100) NOT NULL,
    apellido_materno VARCHAR(100),
    fecha_nacimiento TIMESTAMP NOT NULL,
    telefono BIGINT,
    genero CHAR(1)
);

CREATE TABLE fotos_usuarios (
    id_foto SERIAL PRIMARY KEY,
    foto BYTEA,
    id_usuario INTEGER NOT NULL,
    FOREIGN KEY (id_usuario) REFERENCES usuarios(id_usuario)
);

CREATE UNIQUE INDEX usuarios_1 ON usuarios(email);

CREATE TABLE stock (
    id_articulo SERIAL PRIMARY KEY,
    nombre VARCHAR(100) NOT NULL,
    descripcion TEXT,
    precio DECIMAL(10,2) NOT NULL,
    cantidad INTEGER NOT NULL
);

CREATE TABLE fotos_articulos (
    id_foto SERIAL PRIMARY KEY,
    id_articulo INTEGER NOT NULL,
    fotografia BYTEA NOT NULL,
    FOREIGN KEY (id_articulo) REFERENCES stock(id_articulo)
);

CREATE TABLE carrito_compra (
    id_usuario INTEGER NOT NULL,
    id_articulo INTEGER NOT NULL,
    cantidad INTEGER NOT NULL,
    FOREIGN KEY (id_usuario) REFERENCES usuarios(id_usuario),
    FOREIGN KEY (id_articulo) REFERENCES stock(id_articulo)
);

CREATE UNIQUE INDEX idx_carrito_usuario_articulo ON carrito_compra(id_usuario, id_articulo);