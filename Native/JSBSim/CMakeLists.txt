cmake_minimum_required(VERSION 3.20)
project(FlightLabJSBSim LANGUAGES C CXX)

set(JSBSIM_SOURCE "" CACHE PATH "Source directory of official JSBSim v1.3.3")
if(NOT EXISTS "${JSBSIM_SOURCE}/src/FGFDMExec.h")
    message(FATAL_ERROR "Set JSBSIM_SOURCE to the extracted JSBSim source directory.")
endif()

set(BUILD_SHARED_LIBS ON CACHE BOOL "" FORCE)
set(BUILD_DOCS OFF CACHE BOOL "" FORCE)
set(BUILD_PYTHON_MODULE OFF CACHE BOOL "" FORCE)
set(BUILD_JULIA_PACKAGE OFF CACHE BOOL "" FORCE)
set(BUILD_MATLAB_SFUNCTION OFF CACHE BOOL "" FORCE)
add_subdirectory("${JSBSIM_SOURCE}" jsbsim EXCLUDE_FROM_ALL)

add_library(FlightLabJSBSim SHARED FlightLabJSBSim.cpp)
target_compile_features(FlightLabJSBSim PRIVATE cxx_std_17)
target_link_libraries(FlightLabJSBSim PRIVATE libJSBSim)
set_target_properties(FlightLabJSBSim PROPERTIES PREFIX "")

if(MINGW)
    target_link_options(libJSBSim PRIVATE -static-libstdc++ -static-libgcc)
    target_link_options(FlightLabJSBSim PRIVATE -static-libstdc++ -static-libgcc)
endif()

add_custom_command(TARGET FlightLabJSBSim POST_BUILD
    COMMAND "${CMAKE_COMMAND}" -E copy_if_different "$<TARGET_FILE:libJSBSim>" "$<TARGET_FILE_DIR:FlightLabJSBSim>")
